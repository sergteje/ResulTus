// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using ResulTus.Validation;

namespace ResulTus.Contracts;

public sealed partial class ContractRuleBuilder<T, TProperty>
{
    /// <summary>Checks that a string, array or collection has a length within the given inclusive bounds.</summary>
    /// <param name="min">The minimum length.</param>
    /// <param name="max">The maximum length.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Default message: <c>'{PropertyName}' must have a length between {MinLength} and {MaxLength}. Actual: {TotalLength}.</c>
    /// Null values are skipped. Default code: <c>Contract.Length</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> Length(int min, int max)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(min);
        if (max < min)
        {
            throw new ArgumentOutOfRangeException(nameof(max), max, "The maximum length must not be less than the minimum length.");
        }

        return AddWithValues(nameof(Length),
            "'{PropertyName}' must have a length between {MinLength} and {MaxLength}. Actual: {TotalLength}.",
            value => value is null || LengthOf(value) is not int length || (length >= min && length <= max),
            value => new ContractMessageValues(string.Empty, value)
            {
                MinLength = min,
                MaxLength = max,
                TotalLength = LengthOf(value),
            });
    }

    /// <summary>Checks that a string, array or collection has at least the given length.</summary>
    /// <param name="min">The minimum length.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Default message: <c>'{PropertyName}' must have a minimum length of {MinLength}. Actual: {TotalLength}.</c>
    /// Null values are skipped. Default code: <c>Contract.MinimumLength</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> MinimumLength(int min)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(min);
        return AddWithValues(nameof(MinimumLength),
            "'{PropertyName}' must have a minimum length of {MinLength}. Actual: {TotalLength}.",
            value => value is null || LengthOf(value) is not int length || length >= min,
            value => new ContractMessageValues(string.Empty, value)
            {
                MinLength = min,
                TotalLength = LengthOf(value),
            });
    }

    /// <summary>Checks that a string, array or collection has at most the given length.</summary>
    /// <param name="max">The maximum length.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Default message: <c>'{PropertyName}' must have a maximum length of {MaxLength}. Actual: {TotalLength}.</c>
    /// Null values are skipped. Default code: <c>Contract.MaximumLength</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> MaximumLength(int max)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(max);
        return AddWithValues(nameof(MaximumLength),
            "'{PropertyName}' must have a maximum length of {MaxLength}. Actual: {TotalLength}.",
            value => value is null || LengthOf(value) is not int length || length <= max,
            value => new ContractMessageValues(string.Empty, value)
            {
                MaxLength = max,
                TotalLength = LengthOf(value),
            });
    }

    /// <summary>Checks that a string is a simple email address.</summary>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Rejects empty or whitespace text, missing or repeated at signs, empty local or domain parts and embedded whitespace.
    /// Null values are skipped. Default message: <c>'{PropertyName}' must be an email address.</c>
    /// Default code: <c>Contract.EmailAddress</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> EmailAddress()
    {
        EnsureString(nameof(EmailAddress));
        return Add(nameof(EmailAddress), "'{PropertyName}' must be an email address.",
            static (_, value) => value is null || value is string text && IsEmailAddress(text));
    }

    /// <summary>Checks that a string matches a regular expression across the whole value.</summary>
    /// <param name="pattern">The regular expression pattern.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// The expression is constructed when the rule is registered. Default message:
    /// <c>'{PropertyName}' must match '{Pattern}'.</c> Default code: <c>Contract.Matches</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> Matches(string pattern)
        => Matches(pattern, RegexOptions.None);

    /// <summary>Checks that a string matches a regular expression across the whole value with options.</summary>
    /// <param name="pattern">The regular expression pattern.</param>
    /// <param name="options">The regular expression options.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// The expression is constructed when the rule is registered. Default message:
    /// <c>'{PropertyName}' must match '{Pattern}'.</c> Default code: <c>Contract.Matches</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> Matches(string pattern, RegexOptions options)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        EnsureString(nameof(Matches));
        var regex = new Regex(@"\A(?:" + pattern + @")\z", options | RegexOptions.CultureInvariant);
        return AddWithValues(nameof(Matches), "'{PropertyName}' must match '{Pattern}'.",
            value => value is null || value is string text && regex.IsMatch(text),
            value => new ContractMessageValues(string.Empty, value) { Pattern = pattern });
    }

    /// <summary>Checks a string against a pattern computed from the model during validation.</summary>
    /// <param name="patternProvider">Returns the regular expression pattern.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Default message: <c>'{PropertyName}' must match '{Pattern}'.</c> Default code: <c>Contract.Matches</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> Matches(Func<T, string> patternProvider)
    {
        ArgumentNullException.ThrowIfNull(patternProvider);
        EnsureString(nameof(Matches));
        return MatchesDynamic((instance, _) => patternProvider(instance));
    }

    /// <summary>Checks a string against a pattern computed from the model and property during validation.</summary>
    /// <param name="patternProvider">Returns the regular expression pattern.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Default message: <c>'{PropertyName}' must match '{Pattern}'.</c> Default code: <c>Contract.Matches</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> Matches(Func<T, TProperty, string> patternProvider)
    {
        ArgumentNullException.ThrowIfNull(patternProvider);
        EnsureString(nameof(Matches));
        return MatchesDynamic(patternProvider);
    }

    /// <summary>Checks that an enum value is defined in its enum type.</summary>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">The property type is not an enum or nullable enum.</exception>
    /// <remarks>
    /// Null values are skipped. Default message: <c>'{PropertyName}' must be a defined value of '{ExpectedValue}'.</c>
    /// Default code: <c>Contract.IsInEnum</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> IsInEnum()
    {
        Type propertyType = typeof(TProperty);
        Type enumType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
        if (!enumType.IsEnum)
        {
            throw new InvalidOperationException("IsInEnum requires an enum property.");
        }

        string enumName = enumType.Name;
        return AddWithValues(nameof(IsInEnum), "'{PropertyName}' must be a defined value of '{ExpectedValue}'.",
            value => value is null || Enum.IsDefined(enumType, value),
            value => new ContractMessageValues(string.Empty, value) { ExpectedValue = enumName });
    }

    /// <summary>Checks that a string is a declared name of the given enum type.</summary>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <param name="caseSensitive">Whether names are compared with ordinal case sensitivity.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">The property type is not string.</exception>
    /// <remarks>
    /// Null values are skipped. Default message: <c>'{PropertyName}' must be a valid name of '{ExpectedValue}'.</c>
    /// Default code: <c>Contract.IsEnumName</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> IsEnumName<TEnum>(bool caseSensitive = true)
        where TEnum : struct, Enum
    {
        EnsureString(nameof(IsEnumName));
        var names = new HashSet<string>(
            Enum.GetNames<TEnum>(),
            caseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
        string enumName = typeof(TEnum).Name;
        return AddWithValues(nameof(IsEnumName), "'{PropertyName}' must be a valid name of '{ExpectedValue}'.",
            value => value is null || value is string text && names.Contains(text),
            value => new ContractMessageValues(string.Empty, value) { ExpectedValue = enumName });
    }

    /// <summary>Checks that a decimal value fits within the given total precision and decimal scale.</summary>
    /// <param name="precision">The maximum number of significant digits.</param>
    /// <param name="scale">The maximum number of fractional digits.</param>
    /// <param name="ignoreTrailingZeros">Whether trailing fractional zeros are ignored.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A bound is negative or scale exceeds precision.</exception>
    /// <exception cref="InvalidOperationException">The property type is not decimal or nullable decimal.</exception>
    /// <remarks>
    /// Null values are skipped. Default message:
    /// <c>'{PropertyName}' must have a precision of at most {Precision} digits and a scale of at most {Scale} decimal places.</c>
    /// Default code: <c>Contract.PrecisionScale</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> PrecisionScale(int precision, int scale, bool ignoreTrailingZeros = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(precision);
        ArgumentOutOfRangeException.ThrowIfNegative(scale);
        if (scale > precision)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "The scale must not exceed the precision.");
        }

        Type propertyType = typeof(TProperty);
        if (propertyType != typeof(decimal) && Nullable.GetUnderlyingType(propertyType) != typeof(decimal))
        {
            throw new InvalidOperationException("PrecisionScale requires a decimal property.");
        }

        return AddWithValues(nameof(PrecisionScale),
            "'{PropertyName}' must have a precision of at most {Precision} digits and a scale of at most {Scale} decimal places.",
            value => value is null || IsWithinPrecisionScale(value, precision, scale, ignoreTrailingZeros),
            value => new ContractMessageValues(string.Empty, value)
            {
                Precision = precision,
                Scale = scale,
            });
    }

    /// <summary>Checks that a property is greater than the given value.</summary>
    /// <param name="bound">The exclusive lower bound.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Null values are skipped. Default message: <c>'{PropertyName}' must be greater than '{ComparisonValue}'.</c>
    /// Default code: <c>Contract.GreaterThan</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> GreaterThan(TProperty bound)
    {
        ArgumentNullException.ThrowIfNull(bound);
        return Comparison(nameof(GreaterThan), bound,
            static (value, limit) => Comparer<TProperty>.Default.Compare(value, limit) > 0,
            "'{PropertyName}' must be greater than '{ComparisonValue}'.");
    }

    /// <summary>Checks that a property is greater than or equal to the given value.</summary>
    /// <param name="bound">The lower bound.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Null values are skipped. Default message: <c>'{PropertyName}' must be greater than or equal to '{ComparisonValue}'.</c>
    /// Default code: <c>Contract.GreaterThanOrEqualTo</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> GreaterThanOrEqualTo(TProperty bound)
    {
        ArgumentNullException.ThrowIfNull(bound);
        return Comparison(nameof(GreaterThanOrEqualTo), bound,
            static (value, limit) => Comparer<TProperty>.Default.Compare(value, limit) >= 0,
            "'{PropertyName}' must be greater than or equal to '{ComparisonValue}'.");
    }

    /// <summary>Checks that a property is less than the given value.</summary>
    /// <param name="bound">The exclusive upper bound.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Null values are skipped. Default message: <c>'{PropertyName}' must be less than '{ComparisonValue}'.</c>
    /// Default code: <c>Contract.LessThan</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> LessThan(TProperty bound)
    {
        ArgumentNullException.ThrowIfNull(bound);
        return Comparison(nameof(LessThan), bound,
            static (value, limit) => Comparer<TProperty>.Default.Compare(value, limit) < 0,
            "'{PropertyName}' must be less than '{ComparisonValue}'.");
    }

    /// <summary>Checks that a property is less than or equal to the given value.</summary>
    /// <param name="bound">The upper bound.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Null values are skipped. Default message: <c>'{PropertyName}' must be less than or equal to '{ComparisonValue}'.</c>
    /// Default code: <c>Contract.LessThanOrEqualTo</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> LessThanOrEqualTo(TProperty bound)
    {
        ArgumentNullException.ThrowIfNull(bound);
        return Comparison(nameof(LessThanOrEqualTo), bound,
            static (value, limit) => Comparer<TProperty>.Default.Compare(value, limit) <= 0,
            "'{PropertyName}' must be less than or equal to '{ComparisonValue}'.");
    }

    /// <summary>Checks that a property lies within an inclusive range.</summary>
    /// <param name="from">The inclusive lower bound.</param>
    /// <param name="to">The inclusive upper bound.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Null values are skipped. Default message: <c>'{PropertyName}' must be between {From} and {To}.</c>
    /// Default code: <c>Contract.InclusiveBetween</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> InclusiveBetween(TProperty from, TProperty to)
    {
        ValidateBounds(from, to, allowEqual: true);
        return AddWithValues(nameof(InclusiveBetween), "'{PropertyName}' must be between {From} and {To}.",
            value => value is null || Comparer<TProperty>.Default.Compare(value, from) >= 0
                && Comparer<TProperty>.Default.Compare(value, to) <= 0,
            value => new ContractMessageValues(string.Empty, value) { From = from, To = to });
    }

    /// <summary>Checks that a property lies strictly between two bounds.</summary>
    /// <param name="from">The exclusive lower bound.</param>
    /// <param name="to">The exclusive upper bound.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Null values are skipped. Default message: <c>'{PropertyName}' must be between {From} and {To} (exclusive).</c>
    /// Default code: <c>Contract.ExclusiveBetween</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> ExclusiveBetween(TProperty from, TProperty to)
    {
        ValidateBounds(from, to, allowEqual: false);
        return AddWithValues(nameof(ExclusiveBetween), "'{PropertyName}' must be between {From} and {To} (exclusive).",
            value => value is null || Comparer<TProperty>.Default.Compare(value, from) > 0
                && Comparer<TProperty>.Default.Compare(value, to) < 0,
            value => new ContractMessageValues(string.Empty, value) { From = from, To = to });
    }

    /// <summary>Checks that a property equals the expected value using the default equality comparer.</summary>
    /// <param name="expected">The expected value.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Null values are skipped. Default message: <c>'{PropertyName}' must be equal to '{ExpectedValue}'.</c>
    /// Default code: <c>Contract.Equal</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> Equal(TProperty expected)
        => AddWithValues(nameof(Equal), "'{PropertyName}' must be equal to '{ExpectedValue}'.",
            value => value is null || EqualityComparer<TProperty>.Default.Equals(value, expected),
            value => new ContractMessageValues(string.Empty, value) { ExpectedValue = expected });

    /// <summary>Checks that a property differs from the expected value using the default equality comparer.</summary>
    /// <param name="expected">The value that must differ.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// Null values are skipped. Default message: <c>'{PropertyName}' must not be equal to '{ExpectedValue}'.</c>
    /// Default code: <c>Contract.NotEqual</c>.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> NotEqual(TProperty expected)
        => AddWithValues(nameof(NotEqual), "'{PropertyName}' must not be equal to '{ExpectedValue}'.",
            value => value is null || !EqualityComparer<TProperty>.Default.Equals(value, expected),
            value => new ContractMessageValues(string.Empty, value) { ExpectedValue = expected });

    private ContractRuleBuilder<T, TProperty> MatchesDynamic(Func<T, TProperty, string> patternProvider)
        => AddIssueRule(nameof(Matches), (instance, value, _, path, code, conditions, _) =>
        {
            if (value is null)
            {
                return new((List<ValidationIssue>?)null);
            }

            string pattern = patternProvider(instance, value)
                ?? throw new InvalidOperationException("The regular expression pattern provider returned null.");
            var regex = new Regex(@"\A(?:" + pattern + @")\z", RegexOptions.CultureInvariant);
            if (regex.IsMatch((string)(object)value))
            {
                return new((List<ValidationIssue>?)null);
            }

            var values = new ContractMessageValues(path, value) { Pattern = pattern };
            string template = "'{PropertyName}' must match '{Pattern}'.";
            if (_messageProvider is not null)
            {
                template = _messageProvider(code, template) ?? template;
            }

            return new([new ValidationIssue(
                path, ContractMessageFormatter.Format(template, values, conditions.Culture), code)]);
        }, asyncRule: false);

    private static bool IsWithinPrecisionScale(object value, int precision, int scale, bool ignoreTrailingZeros)
    {
        decimal number = (decimal)value;
        string text = Math.Abs(number).ToString(CultureInfo.InvariantCulture);
        int dot = text.IndexOf('.');
        string integer = dot < 0 ? text : text[..dot];
        string fraction = dot < 0 ? string.Empty : text[(dot + 1)..];
        if (ignoreTrailingZeros)
        {
            fraction = fraction.TrimEnd('0');
        }

        if (fraction.Length > scale)
        {
            return false;
        }

        integer = integer.TrimStart('0');
        int integerDigits = integer.Length;
        if (integerDigits == 0 && fraction.Length == 0)
        {
            integerDigits = 1;
        }

        return integerDigits + fraction.Length <= precision;
    }

    private ContractRuleBuilder<T, TProperty> Comparison(
        string name, TProperty bound, Func<TProperty, TProperty, bool> compare, string message)
        => AddWithValues(name, message,
            value => value is null || compare(value, bound),
            value => new ContractMessageValues(string.Empty, value) { ComparisonValue = bound });

    private static void ValidateBounds(TProperty from, TProperty to, bool allowEqual)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        int comparison = Comparer<TProperty>.Default.Compare(from, to);
        if (comparison > 0 || (!allowEqual && comparison == 0))
        {
            throw new ArgumentOutOfRangeException(nameof(to), to,
                "The upper bound must be greater than the lower bound.");
        }
    }

    private static void EnsureString(string ruleName)
    {
        if (typeof(TProperty) != typeof(string))
        {
            throw new InvalidOperationException($"{ruleName} requires a string property.");
        }
    }

    private static bool IsEmailAddress(string text)
    {
        if (text.Length == 0)
        {
            return false;
        }

        foreach (char character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                return false;
            }
        }

        int at = text.IndexOf('@');
        return at > 0 && at == text.LastIndexOf('@') && at < text.Length - 1;
    }

    private static int? LengthOf(TProperty value)
    {
        if (value is null)
        {
            return null;
        }

        if (value is string text)
        {
            return text.Length;
        }

        if (value is Array array)
        {
            return array.Length;
        }

        if (value is ICollection collection)
        {
            return collection.Count;
        }

        if (value is IEnumerable sequence)
        {
            int count = 0;
            foreach (object? _ in sequence)
            {
                count++;
            }

            return count;
        }

        return null;
    }
}
