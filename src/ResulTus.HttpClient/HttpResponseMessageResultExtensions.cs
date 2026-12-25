// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace ResulTus.HttpClient;

/// <summary>
/// Converts an <see cref="System.Net.Http.HttpResponseMessage"/> into a
/// <c>Result&lt;TSuccess, HttpClientError&gt;</c> (or a <c>Result&lt;HttpResponseMessage, HttpClientError&gt;</c>)
/// without throwing for ordinary HTTP failures.
/// </summary>
/// <remarks>
/// <para>
/// A 2xx response is a success: the typed conversions deserialize its JSON body, while the raw
/// conversion returns the response itself. A non-2xx response is a
/// <see cref="HttpClientFailureKind.StatusError"/> failure carrying the actual status and, when the
/// content type is <c>application/problem+json</c>, a parsed <see cref="HttpProblemDetails"/> within the
/// default 1 MiB byte budget (or an explicit per-call budget). A
/// malformed JSON body on a 2xx response is an <see cref="HttpClientFailureKind.InvalidResponse"/>
/// failure. None of these conversions disposes the caller-owned response.
/// </para>
/// <para>
/// There are two ways to deserialize the typed value, and the difference is exactly the difference
/// between what a reflection-based serializer can resolve and what Native AOT can:
/// </para>
/// <list type="bullet">
/// <item>
/// <description>
/// <b>Source-generated metadata — AOT-suitable.</b> The typed overload taking a
/// <see cref="JsonTypeInfo{T}"/> stores the metadata the source generator emitted and never consults
/// ambient options for the value type.
/// </description>
/// </item>
/// <item>
/// <description>
/// <b>Ambient options — not AOT-safe.</b> The options-based convenience overload resolves the
/// converter for the value type from the supplied <see cref="JsonSerializerOptions"/>, which is the
/// reflection path. Native AOT callers should use the <see cref="JsonTypeInfo{T}"/> overload instead.
/// </description>
/// </item>
/// </list>
/// <para>
/// Cancellation is control flow, not an HTTP failure: a cancelled token surfaces as
/// <see cref="OperationCanceledException"/> from the awaited read and is never converted into an
/// <see cref="HttpClientError"/>.
/// </para>
/// </remarks>
public static class HttpResponseMessageResultExtensions
{
    internal const int DefaultMaximumProblemDetailsBytes = 1024 * 1024;

    private const string ProblemDetailsLimitMessage = "The problem details body exceeds the configured byte limit.";
    private const string SuccessBodyLimitMessage = "The response body exceeds HttpClient.MaxResponseContentBufferSize.";

    internal static void ValidateProblemDetailsLimit(int maximumProblemDetailsBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumProblemDetailsBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumProblemDetailsBytes, Array.MaxLength);
    }

    /// <summary>
    /// Converts <paramref name="response"/> into a <c>Result&lt;TSuccess, HttpClientError&gt;</c> using
    /// source-generated metadata for the value type.
    /// </summary>
    /// <typeparam name="TSuccess">The type to deserialize a successful (2xx) JSON body into.</typeparam>
    /// <param name="response">The caller-owned response to convert. It is never disposed.</param>
    /// <param name="jsonTypeInfo">
    /// The <see cref="JsonTypeInfo{T}"/> metadata for <typeparamref name="TSuccess"/> emitted by a
    /// source-generated <c>JsonSerializerContext</c> declaring <c>[JsonSerializable(typeof(TSuccess))]</c>.
    /// This is the Native AOT route.
    /// </param>
    /// <param name="cancellationToken">A token that cancels reading and deserializing the body.</param>
    /// <returns>
    /// A success holding the deserialized value for a 2xx response, or an <see cref="HttpClientError"/>
    /// failure: <see cref="HttpClientFailureKind.StatusError"/> for a non-2xx response, or
    /// <see cref="HttpClientFailureKind.InvalidResponse"/> when a 2xx body is malformed.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="response"/> or <paramref name="jsonTypeInfo"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The <paramref name="cancellationToken"/> was cancelled.</exception>
    public static Task<Result<TSuccess, HttpClientError>> ToResultAsync<TSuccess>(
        this HttpResponseMessage response,
        JsonTypeInfo<TSuccess> jsonTypeInfo,
        CancellationToken cancellationToken = default)
        => response.ToResultAsync<TSuccess>(jsonTypeInfo, cancellationToken, DefaultMaximumProblemDetailsBytes);

    /// <summary>
    /// Converts the response using an explicit per-call ProblemDetails byte budget.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the successful JSON value.</typeparam>
    /// <param name="response">The caller-owned response. It is never disposed.</param>
    /// <param name="jsonTypeInfo">Source-generated metadata (the Native AOT route).</param>
    /// <param name="cancellationToken">A token that cancels reading and deserializing the body.</param>
    /// <param name="maximumProblemDetailsBytes">The bytes accepted in a problem body; positive and at most <see cref="Array.MaxLength"/>.</param>
    /// <returns>The converted success or failure, preserving the actual HTTP status for a rejected problem body.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="response"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximumProblemDetailsBytes"/> is outside the supported range.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled the body read.</exception>
    public static async Task<Result<TSuccess, HttpClientError>> ToResultAsync<TSuccess>(
        this HttpResponseMessage response,
        JsonTypeInfo<TSuccess> jsonTypeInfo,
        CancellationToken cancellationToken,
        int maximumProblemDetailsBytes)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        ValidateProblemDetailsLimit(maximumProblemDetailsBytes);

        if (response.IsSuccessStatusCode)
        {
            return await ReadValueAsync(response, jsonTypeInfo, null, cancellationToken).ConfigureAwait(false);
        }

        return Result<TSuccess, HttpClientError>.Failure(
            await ReadStatusErrorAsync(response, maximumProblemDetailsBytes, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// Converts <paramref name="response"/> into a <c>Result&lt;TSuccess, HttpClientError&gt;</c> using
    /// the supplied <see cref="JsonSerializerOptions"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The type to deserialize a successful (2xx) JSON body into.</typeparam>
    /// <param name="response">The caller-owned response to convert. It is never disposed.</param>
    /// <param name="options">The <see cref="JsonSerializerOptions"/> used to deserialize the body.</param>
    /// <param name="cancellationToken">A token that cancels reading and deserializing the body.</param>
    /// <returns>
    /// A success holding the deserialized value for a 2xx response, or an <see cref="HttpClientError"/>
    /// failure: <see cref="HttpClientFailureKind.StatusError"/> for a non-2xx response, or
    /// <see cref="HttpClientFailureKind.InvalidResponse"/> when a 2xx body is malformed.
    /// </returns>
    /// <remarks>
    /// This is the reflection-based convenience path: the converter for <typeparamref name="TSuccess"/>
    /// is resolved from <paramref name="options"/>, which requires dynamic and unreferenced code. Native
    /// AOT callers should use the <see cref="JsonTypeInfo{T}"/> overload instead.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="response"/> or <paramref name="options"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The <paramref name="cancellationToken"/> was cancelled.</exception>
    public static Task<Result<TSuccess, HttpClientError>> ToResultAsync<TSuccess>(
        this HttpResponseMessage response,
        JsonSerializerOptions options,
        CancellationToken cancellationToken = default)
        => response.ToResultAsync<TSuccess>(options, cancellationToken, DefaultMaximumProblemDetailsBytes);

    /// <summary>
    /// Converts the response using an explicit per-call ProblemDetails byte budget.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the successful JSON value.</typeparam>
    /// <param name="response">The caller-owned response. It is never disposed.</param>
    /// <param name="options">Serializer options (the reflection-based route).</param>
    /// <param name="cancellationToken">A token that cancels reading and deserializing the body.</param>
    /// <param name="maximumProblemDetailsBytes">The bytes accepted in a problem body; positive and at most <see cref="Array.MaxLength"/>.</param>
    /// <returns>The converted success or failure, preserving the actual HTTP status for a rejected problem body.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="response"/> or <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximumProblemDetailsBytes"/> is outside the supported range.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled the body read.</exception>
    public static async Task<Result<TSuccess, HttpClientError>> ToResultAsync<TSuccess>(
        this HttpResponseMessage response,
        JsonSerializerOptions options,
        CancellationToken cancellationToken,
        int maximumProblemDetailsBytes)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(options);
        ValidateProblemDetailsLimit(maximumProblemDetailsBytes);

        if (response.IsSuccessStatusCode)
        {
            return await ReadValueAsync<TSuccess>(response, null, options, cancellationToken).ConfigureAwait(false);
        }

        return Result<TSuccess, HttpClientError>.Failure(
            await ReadStatusErrorAsync(response, maximumProblemDetailsBytes, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// Converts <paramref name="response"/> into a <c>Result&lt;HttpResponseMessage, HttpClientError&gt;</c>
    /// carrying the raw response on success.
    /// </summary>
    /// <param name="response">The caller-owned response to convert. It is never disposed.</param>
    /// <param name="cancellationToken">A token that cancels reading a problem details body, when one is read.</param>
    /// <returns>
    /// A success holding <paramref name="response"/> for a 2xx response, or an <see cref="HttpClientError"/>
    /// failure: <see cref="HttpClientFailureKind.StatusError"/> for a non-2xx response.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="response"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The <paramref name="cancellationToken"/> was cancelled while reading a problem details body.</exception>
    public static Task<Result<HttpResponseMessage, HttpClientError>> ToResultAsync(
        this HttpResponseMessage response,
        CancellationToken cancellationToken = default)
        => response.ToResultAsync(cancellationToken, DefaultMaximumProblemDetailsBytes);

    /// <summary>
    /// Converts the raw response using an explicit per-call ProblemDetails byte budget.
    /// </summary>
    /// <param name="response">The caller-owned response. It is never disposed.</param>
    /// <param name="cancellationToken">A token that cancels reading a problem body.</param>
    /// <param name="maximumProblemDetailsBytes">The bytes accepted in a problem body; positive and at most <see cref="Array.MaxLength"/>.</param>
    /// <returns>The raw response on success, or a status error on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="response"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximumProblemDetailsBytes"/> is outside the supported range.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled the body read.</exception>
    public static async Task<Result<HttpResponseMessage, HttpClientError>> ToResultAsync(
        this HttpResponseMessage response,
        CancellationToken cancellationToken,
        int maximumProblemDetailsBytes)
    {
        ArgumentNullException.ThrowIfNull(response);
        ValidateProblemDetailsLimit(maximumProblemDetailsBytes);

        if (response.IsSuccessStatusCode)
        {
            return Result<HttpResponseMessage, HttpClientError>.Success(response);
        }

        return Result<HttpResponseMessage, HttpClientError>.Failure(
            await ReadStatusErrorAsync(response, maximumProblemDetailsBytes, cancellationToken).ConfigureAwait(false));
    }

    internal static async Task<Result<TSuccess, HttpClientError>> ConvertOwnedResponseAsync<TSuccess>(
        HttpResponseMessage response,
        JsonTypeInfo<TSuccess>? jsonTypeInfo,
        JsonSerializerOptions? options,
        CancellationToken cancellationToken,
        int maximumProblemDetailsBytes,
        long maximumBufferedBodyBytes)
    {
        if (response.IsSuccessStatusCode)
        {
            // Headers-only completion is necessary for error bodies, but must not remove the
            // HttpClient.MaxResponseContentBufferSize protection from successful typed sends.
            var limit = (int)Math.Min(maximumBufferedBodyBytes, Array.MaxLength);
            return await ReadValueAsync(response, jsonTypeInfo, options, cancellationToken, limit)
                .ConfigureAwait(false);
        }

        // Respect a stricter caller-configured HttpClient buffer cap on error responses, too.
        var problemLimit = (int)Math.Min(maximumProblemDetailsBytes, maximumBufferedBodyBytes);
        return Result<TSuccess, HttpClientError>.Failure(
            await ReadStatusErrorAsync(response, problemLimit, cancellationToken).ConfigureAwait(false));
    }

    [UnconditionalSuppressMessage(
        "Aot",
        "IL3050:RequiresDynamicCode",
        Justification = "Only the JsonSerializerOptions overloads reach the reflection branch; the metadata overloads use JsonTypeInfo<TSuccess> exclusively.")]
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026:RequiresUnreferencedCode",
        Justification = "Only the JsonSerializerOptions overloads reach the reflection branch; the metadata overloads use JsonTypeInfo<TSuccess> exclusively.")]
    private static async Task<Result<TSuccess, HttpClientError>> ReadValueAsync<TSuccess>(
        HttpResponseMessage response,
        JsonTypeInfo<TSuccess>? jsonTypeInfo,
        JsonSerializerOptions? options,
        CancellationToken cancellationToken,
        int? maximumBodyBytes = null)
    {
        if (response.Content is null)
        {
            return Result<TSuccess, HttpClientError>.Failure(
                HttpClientError.InvalidResponse(response.StatusCode, new JsonException("The response had no content to deserialize.")));
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            // The owned typed-send path used to let HttpClient buffer successful content with its
            // configured cap. Keep that contract (with body cancellation); supplied responses
            // still stream straight from the caller-owned content.
            using var buffered = maximumBodyBytes is { } limit
                ? new BoundedContentBuffer(limit, cancellationToken, isProblemDetails: false)
                : null;
            Stream stream;
            if (buffered is not null)
            {
                if (response.Content.Headers.ContentLength > maximumBodyBytes)
                {
                    throw new HttpRequestException(SuccessBodyLimitMessage);
                }

                await response.Content.CopyToAsync(buffered, cancellationToken).ConfigureAwait(false);
                stream = buffered.OpenRead();
            }
            else
            {
                stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            }

            var value = jsonTypeInfo is not null
                ? await JsonSerializer.DeserializeAsync(stream, jsonTypeInfo, cancellationToken).ConfigureAwait(false)
                : await JsonSerializer.DeserializeAsync<TSuccess>(stream, options, cancellationToken).ConfigureAwait(false);
            return Result<TSuccess, HttpClientError>.Success(value!);
        }
        catch (OperationCanceledException)
        {
            // Cancellation is control flow, not an HTTP failure: preserve it untouched.
            throw;
        }
        catch (JsonException ex)
        {
            return Result<TSuccess, HttpClientError>.Failure(
                HttpClientError.InvalidResponse(response.StatusCode, ex));
        }
    }

    private static async Task<HttpClientError> ReadStatusErrorAsync(
        HttpResponseMessage response,
        int maximumProblemDetailsBytes,
        CancellationToken cancellationToken)
    {
        var status = response.StatusCode;

        if (response.Content is null)
        {
            return HttpClientError.StatusError(status);
        }

        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (!string.Equals(mediaType, "application/problem+json", StringComparison.OrdinalIgnoreCase))
        {
            return HttpClientError.StatusError(status);
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (response.Content.Headers.ContentLength > maximumProblemDetailsBytes)
            {
                throw new JsonException(ProblemDetailsLimitMessage);
            }

            // CopyToAsync avoids ReadAsStreamAsync's implicit buffering for HttpContent implementations
            // that only serialize to a destination. The destination refuses an oversized write before copying
            // any of it, independent of Content-Length; the source may have read ahead by a copy chunk.
            using var bytes = new BoundedContentBuffer(maximumProblemDetailsBytes, cancellationToken, isProblemDetails: true);
            await response.Content.CopyToAsync(bytes, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            if (bytes.Length == 0)
            {
                // Absent body: keep the status, leave ProblemDetails unset, no parsing exception.
                return HttpClientError.StatusError(status);
            }

            return HttpClientError.StatusError(status, ParseProblemDetails(bytes.Written));
        }
        catch (OperationCanceledException)
        {
            // Cancellation is control flow, not an HTTP failure: preserve it untouched.
            throw;
        }
        catch (JsonException ex)
        {
            // Malformed problem document: keep the status, leave ProblemDetails unset, retain the parsing exception.
            return HttpClientError.StatusError(status, exception: ex);
        }
    }

    private sealed class BoundedContentBuffer(
        int maximumBytes, CancellationToken cancellationToken, bool isProblemDetails) : Stream
    {
        private readonly MemoryStream _buffer = new();

        public ReadOnlyMemory<byte> Written => _buffer.GetBuffer().AsMemory(0, (int)_buffer.Length);

        public Stream OpenRead()
        {
            _buffer.Position = 0;
            return _buffer;
        }

        public override long Length => _buffer.Length;
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
            => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var required = _buffer.Length + buffer.Length;
            if (required > maximumBytes)
            {
                if (isProblemDetails)
                {
                    throw new JsonException(ProblemDetailsLimitMessage);
                }

                throw new HttpRequestException(SuccessBodyLimitMessage);
            }

            // Geometric growth stays inside the budget; parsing reuses this buffer, avoiding another copy.
            if (required > _buffer.Capacity)
            {
                _buffer.Capacity = (int)Math.Min(maximumBytes, Math.Max(required, 2L * _buffer.Capacity));
            }

            _buffer.Write(buffer);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(buffer, offset, count);
            return Task.CompletedTask;
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(buffer.Span);
            return ValueTask.CompletedTask;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _buffer.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private static HttpProblemDetails ParseProblemDetails(ReadOnlyMemory<byte> utf8Json)
    {
        using var document = JsonDocument.Parse(utf8Json);

        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The problem details document must be a JSON object.");
        }

        string? type = null;
        string? title = null;
        int? status = null;
        string? detail = null;
        string? instance = null;
        Dictionary<string, JsonElement>? extensions = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in root.EnumerateObject())
        {
            var name = DecodeText(property, readName: true)!;
            if (!seen.Add(name))
            {
                throw new JsonException("A problem details member is duplicated.");
            }

            switch (name)
            {
                case "type":
                    type = ReadProblemString(property, "type");
                    break;
                case "title":
                    title = ReadProblemString(property, "title");
                    break;
                case "status":
                    status = ReadProblemStatus(property);
                    break;
                case "detail":
                    detail = ReadProblemString(property, "detail");
                    break;
                case "instance":
                    instance = ReadProblemString(property, "instance");
                    break;
                default:
                    (extensions ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal))
                        .Add(name, CloneExtension(property.Value));

                    break;
            }
        }

        return new HttpProblemDetails(type, title, status, detail, instance, extensions);
    }

    private static JsonElement CloneExtension(JsonElement value)
    {
        try
        {
            // The input document already has bounded bytes and the parser's maximum depth. Walk
            // the extensions once to reject malformed text without changing their JSON structure.
            ValidateExtensionText(value);
            // Clone detaches the JsonElement from the source document, which is disposed below.
            return value.Clone();
        }
        catch (InvalidOperationException exception)
        {
            throw new JsonException("Invalid Unicode in the problem details document.", exception);
        }
    }

    private static void ValidateExtensionText(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                _ = value.GetString();
                break;

            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                {
                    _ = property.Name;
                    ValidateExtensionText(property.Value);
                }

                break;

            case JsonValueKind.Array:
                foreach (var item in value.EnumerateArray())
                {
                    ValidateExtensionText(item);
                }

                break;
        }
    }

    // JsonDocument defers Unicode decoding until a name or string is materialized.
    private static string? DecodeText(JsonProperty property, bool readName)
    {
        try
        {
            return readName ? property.Name : property.Value.GetString();
        }
        catch (InvalidOperationException exception)
        {
            throw new JsonException("Invalid Unicode in the problem details document.", exception);
        }
    }

    private static string? ReadProblemString(JsonProperty property, string name)
    {
        return property.Value.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.String => DecodeText(property, readName: false),
            _ => throw new JsonException($"The '{name}' member of a problem details document must be a string or null."),
        };
    }

    private static int? ReadProblemStatus(JsonProperty property)
    {
        if (property.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (property.Value.ValueKind != JsonValueKind.Number)
        {
            throw new JsonException("The 'status' member of a problem details document must be an integer or null.");
        }

        if (property.Value.TryGetInt32(out var status))
        {
            return status;
        }

        throw new JsonException("The 'status' member of a problem details document must be an integer or null.");
    }
}
