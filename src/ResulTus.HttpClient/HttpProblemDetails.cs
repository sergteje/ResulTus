// Copyright (c) ResulTus. All rights reserved.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace ResulTus.HttpClient;

/// <summary>
/// Represents an RFC 9457 problem details document, independent of ASP.NET Core.
/// </summary>
/// <remarks>
/// <para>
/// Carries the five RFC 9457 standard members (<c>type</c>, <c>title</c>, <c>status</c>,
/// <c>detail</c>, <c>instance</c>) plus any unknown extension members, including the validation
/// <c>errors</c> member, without referencing ASP.NET Core's <c>ProblemDetails</c> type.
/// </para>
/// <para>
/// This is a sealed class rather than a readonly record struct. The library's inline struct error
/// (<see cref="Error"/>) is chosen for its tiny, reference-free layout; this type instead owns a
/// dictionary of arbitrary JSON values, which is exactly the reference-holding payload that
/// convention avoids. Extension values are stored as <see cref="JsonElement"/>, the built-in faithful
/// representation of an arbitrary JSON value.
/// </para>
/// </remarks>
public sealed class HttpProblemDetails : IEquatable<HttpProblemDetails>
{
    private readonly IReadOnlyDictionary<string, JsonElement>? _extensions;

    /// <summary>
    /// Initializes a new <see cref="HttpProblemDetails"/>.
    /// </summary>
    /// <param name="type">The optional <c>type</c> member — a URI reference identifying the problem type.</param>
    /// <param name="title">The optional <c>title</c> member — a short, human-readable summary of the problem type.</param>
    /// <param name="status">The optional <c>status</c> member — the HTTP status code as a number.</param>
    /// <param name="detail">The optional <c>detail</c> member — a human-readable explanation specific to this occurrence.</param>
    /// <param name="instance">The optional <c>instance</c> member — a URI reference identifying the specific occurrence.</param>
    /// <param name="extensions">
    /// The optional extension members beyond the standard set, including <c>errors</c>. The dictionary
    /// is defensively copied; a <c>null</c> or empty dictionary is normalized to no extensions.
    /// </param>
    public HttpProblemDetails(
        string? type = null,
        string? title = null,
        int? status = null,
        string? detail = null,
        string? instance = null,
        IReadOnlyDictionary<string, JsonElement>? extensions = null)
    {
        Type = type;
        Title = title;
        Status = status;
        Detail = detail;
        Instance = instance;
        _extensions = extensions is null or { Count: 0 }
            ? null
            : new ReadOnlyDictionary<string, JsonElement>(new Dictionary<string, JsonElement>(extensions));
    }

    /// <summary>
    /// Gets the <c>type</c> member — a URI reference identifying the problem type (RFC 9457 §3.1.1).
    /// </summary>
    public string? Type { get; }

    /// <summary>
    /// Gets the <c>title</c> member — a short, human-readable summary of the problem type.
    /// </summary>
    public string? Title { get; }

    /// <summary>
    /// Gets the <c>status</c> member — the HTTP status code as a number (RFC 9457 §3.1.2).
    /// </summary>
    public int? Status { get; }

    /// <summary>
    /// Gets the <c>detail</c> member — a human-readable explanation specific to this occurrence.
    /// </summary>
    public string? Detail { get; }

    /// <summary>
    /// Gets the <c>instance</c> member — a URI reference identifying the specific occurrence.
    /// </summary>
    public string? Instance { get; }

    /// <summary>
    /// Gets the extension members beyond the standard set, including <c>errors</c>, as
    /// <see cref="JsonElement"/> values. <c>null</c> when the document has no extension members.
    /// </summary>
    /// <remarks>
    /// The returned dictionary is read-only and defensively copied from the constructor argument. The
    /// validation <c>errors</c> member (RFC 9457 §3.2.2) is retained here as an ordinary extension
    /// member, exactly as the ASP.NET Core adapter renders it. Extension <see cref="JsonElement"/>
    /// values reference the caller's source document, so a converter must keep that document alive.
    /// </remarks>
    public IReadOnlyDictionary<string, JsonElement>? Extensions => _extensions;

    /// <summary>
    /// Determines whether this document equals another by value: the five standard members plus the
    /// extension members, compared structurally.
    /// </summary>
    /// <param name="other">The document to compare with.</param>
    /// <returns><c>true</c> when the documents are equal; otherwise <c>false</c>.</returns>
    public bool Equals(HttpProblemDetails? other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return string.Equals(Type, other.Type, StringComparison.Ordinal)
            && string.Equals(Title, other.Title, StringComparison.Ordinal)
            && Status == other.Status
            && string.Equals(Detail, other.Detail, StringComparison.Ordinal)
            && string.Equals(Instance, other.Instance, StringComparison.Ordinal)
            && ExtensionsEqual(_extensions, other._extensions);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as HttpProblemDetails);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Type);
        hash.Add(Title);
        hash.Add(Status);
        hash.Add(Detail);
        hash.Add(Instance);
        hash.Add(ExtensionsHash(_extensions));
        return hash.ToHashCode();
    }

    /// <summary>
    /// Determines whether two documents are equal.
    /// </summary>
    /// <param name="left">The first document to compare.</param>
    /// <param name="right">The second document to compare.</param>
    /// <returns><c>true</c> when the documents are equal; otherwise <c>false</c>.</returns>
    public static bool operator ==(HttpProblemDetails? left, HttpProblemDetails? right)
        => left is null ? right is null : left.Equals(right);

    /// <summary>
    /// Determines whether two documents are not equal.
    /// </summary>
    /// <param name="left">The first document to compare.</param>
    /// <param name="right">The second document to compare.</param>
    /// <returns><c>true</c> when the documents are not equal; otherwise <c>false</c>.</returns>
    public static bool operator !=(HttpProblemDetails? left, HttpProblemDetails? right)
        => !(left == right);

    /// <summary>
    /// Compares two extension dictionaries structurally: the same keys and structurally equal
    /// <see cref="JsonElement"/> values.
    /// </summary>
    /// <param name="left">The first dictionary to compare, or <c>null</c>.</param>
    /// <param name="right">The second dictionary to compare, or <c>null</c>.</param>
    /// <returns><c>true</c> when both are <c>null</c> or structurally equal; otherwise <c>false</c>.</returns>
    private static bool ExtensionsEqual(
        IReadOnlyDictionary<string, JsonElement>? left,
        IReadOnlyDictionary<string, JsonElement>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        foreach (var pair in left)
        {
            if (!right.TryGetValue(pair.Key, out var value) || !ElementsEqual(pair.Value, value))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Compares two extension values by content. <see cref="JsonElement"/> does not implement
    /// value equality of its own (its members reference the document they were parsed from), so
    /// two documents parsed separately never compare equal through it — content is what matters.
    /// </summary>
    /// <param name="left">The left element.</param>
    /// <param name="right">The right element.</param>
    /// <returns><c>true</c> when the two elements carry the same JSON content.</returns>
    private static bool ElementsEqual(JsonElement left, JsonElement right)
    {
#if NET9_0_OR_GREATER
        return JsonElement.DeepEquals(left, right);
#else
        // The JsonNode fallback cannot materialize object members that repeat a name. Compare
        // JsonElement directly, including the relative order of repeated names, and retain the
        // .NET 8 fallback's lexical number comparison.
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (left.ValueKind != right.ValueKind)
        {
            return false;
        }

        switch (left.ValueKind)
        {
            case JsonValueKind.Object:
                var leftProperties = OrderedProperties(left).ToArray();
                var rightProperties = OrderedProperties(right).ToArray();
                if (leftProperties.Length != rightProperties.Length)
                {
                    return false;
                }

                for (var index = 0; index < leftProperties.Length; index++)
                {
                    if (!string.Equals(leftProperties[index].Name, rightProperties[index].Name, StringComparison.Ordinal)
                        || !ElementsEqual(leftProperties[index].Value, rightProperties[index].Value))
                    {
                        return false;
                    }
                }

                return true;

            case JsonValueKind.Array:
                if (left.GetArrayLength() != right.GetArrayLength())
                {
                    return false;
                }

                var rightItems = right.EnumerateArray();
                foreach (var item in left.EnumerateArray())
                {
                    rightItems.MoveNext();
                    if (!ElementsEqual(item, rightItems.Current))
                    {
                        return false;
                    }
                }

                return true;

            case JsonValueKind.String:
                return string.Equals(left.GetString(), right.GetString(), StringComparison.Ordinal);

            case JsonValueKind.Number:
                return string.Equals(left.GetRawText(), right.GetRawText(), StringComparison.Ordinal);

            default:
                return true;
        }
#endif
    }

    // OrderBy is stable: property order is irrelevant except within occurrences of the same name.
    private static IOrderedEnumerable<JsonProperty> OrderedProperties(JsonElement element)
        => element.EnumerateObject().OrderBy(static property => property.Name, StringComparer.Ordinal);

    /// <summary>
    /// Computes a content-based hash over an extension dictionary, order-independent so that two
    /// structurally equal dictionaries hash alike regardless of insertion order.
    /// </summary>
    /// <param name="extensions">The dictionary to hash, or <c>null</c>.</param>
    /// <returns>The combined hash code, or <c>0</c> when <paramref name="extensions"/> is <c>null</c>.</returns>
    private static int ExtensionsHash(IReadOnlyDictionary<string, JsonElement>? extensions)
    {
        if (extensions is null)
        {
            return 0;
        }

        var hash = new HashCode();
        foreach (var pair in extensions.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            hash.Add(pair.Key, StringComparer.Ordinal);
            hash.Add(ElementHash(pair.Value));
        }

        return hash.ToHashCode();
    }

    private static int ElementHash(JsonElement value)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        var hash = new HashCode();
        hash.Add(value.ValueKind);
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in OrderedProperties(value))
                {
                    hash.Add(property.Name, StringComparer.Ordinal);
                    hash.Add(ElementHash(property.Value));
                }

                break;

            case JsonValueKind.Array:
                foreach (var item in value.EnumerateArray())
                {
                    hash.Add(ElementHash(item));
                }

                break;

            case JsonValueKind.String:
                hash.Add(value.GetString(), StringComparer.Ordinal);
                break;

            case JsonValueKind.Number:
                AddNumberHash(ref hash, value.GetRawText().AsSpan());
                break;
        }

        return hash.ToHashCode();
    }

    // Hash the normal-form significand, sign and exponent. Equal numeric representations (for
    // example 100 and 1e2) must hash alike on frameworks with mathematical JsonElement equality.
    // The exponent is accumulated modulo 2^32: hashes need not distinguish unequal values, and
    // untrusted exponents can have arbitrarily many digits without needing a wider numeric parser.
    private static void AddNumberHash(ref HashCode hash, ReadOnlySpan<char> number)
    {
        var exponentIndex = number.IndexOfAny('e', 'E');
        var significand = exponentIndex < 0 ? number : number[..exponentIndex];
        var exponent = 0u;
        if (exponentIndex >= 0)
        {
            var exponentText = number[(exponentIndex + 1)..];
            var negativeExponent = exponentText[0] == '-';
            if (exponentText[0] is '-' or '+')
            {
                exponentText = exponentText[1..];
            }

            foreach (var digit in exponentText)
            {
                exponent = unchecked(exponent * 10 + (uint)(digit - '0'));
            }

            if (negativeExponent)
            {
                exponent = unchecked(0u - exponent);
            }
        }

        var point = significand.IndexOf('.');
        if (point >= 0)
        {
            exponent = unchecked(exponent - (uint)(significand.Length - point - 1));
        }

        var last = significand.Length - 1;
        while (last >= 0 && significand[last] is '0' or '.')
        {
            if (significand[last--] == '0')
            {
                exponent = unchecked(exponent + 1);
            }
        }

        var negative = significand[0] == '-';
        var first = negative ? 1 : 0;
        while (first <= last && significand[first] is '0' or '.')
        {
            first++;
        }

        if (first > last)
        {
            // All spellings of zero, including negative zero, share one hash.
            hash.Add(0);
            return;
        }

        hash.Add(negative);
        hash.Add(exponent);
        for (; first <= last; first++)
        {
            if (significand[first] != '.')
            {
                hash.Add(significand[first]);
            }
        }
    }
}
