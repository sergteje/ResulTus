// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Globalization;
using System.Text;

namespace ResulTus.Contracts;

internal static class ContractMessageFormatter
{
    internal static string Format(string template, in ContractMessageValues values, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.InvariantCulture;
        var output = new StringBuilder(template.Length);
        for (int index = 0; index < template.Length; index++)
        {
            char current = template[index];
            if (current == '{')
            {
                if (index + 1 < template.Length && template[index + 1] == '{')
                {
                    output.Append('{');
                    index++;
                    continue;
                }

                int close = template.IndexOf('}', index + 1);
                if (close < 0)
                {
                    output.Append(template, index, template.Length - index);
                    break;
                }

                var token = template.Substring(index + 1, close - index - 1);
                if (TryResolve(token, values, culture, out var replacement))
                {
                    output.Append(replacement);
                }
                else
                {
                    output.Append(template, index, close - index + 1);
                }

                index = close;
                continue;
            }

            if (current == '}' && index + 1 < template.Length && template[index + 1] == '}')
            {
                output.Append('}');
                index++;
                continue;
            }

            output.Append(current);
        }

        return output.ToString();
    }

    private static bool TryResolve(string token, in ContractMessageValues values, CultureInfo culture, out string replacement)
    {
        switch (token)
        {
            case "PropertyName":
                replacement = values.PropertyName;
                return true;
            case "PropertyValue":
                replacement = FormatValue(values.PropertyValue, culture);
                return true;
            case "MinLength":
                return TryFormat(values.MinLength, culture, out replacement);
            case "MaxLength":
                return TryFormat(values.MaxLength, culture, out replacement);
            case "TotalLength":
                return TryFormat(values.TotalLength, culture, out replacement);
            case "ComparisonValue":
                return TryFormatPresent(values.ComparisonValue, culture, out replacement);
            case "From":
                return TryFormatPresent(values.From, culture, out replacement);
            case "To":
                return TryFormatPresent(values.To, culture, out replacement);
            case "ExpectedValue":
                return TryFormatPresent(values.ExpectedValue, culture, out replacement);
            case "Precision":
                return TryFormat(values.Precision, culture, out replacement);
            case "Scale":
                return TryFormat(values.Scale, culture, out replacement);
            case "Pattern":
                if (values.Pattern is not null)
                {
                    replacement = values.Pattern;
                    return true;
                }

                break;
        }

        if (int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out int argument)
            && values.Arguments is not null && argument < values.Arguments.Length)
        {
            replacement = FormatValue(values.Arguments[argument], culture);
            return true;
        }

        replacement = string.Empty;
        return false;
    }

    private static bool TryFormat(int? value, CultureInfo culture, out string replacement)
    {
        if (value.HasValue)
        {
            replacement = value.Value.ToString(culture);
            return true;
        }

        replacement = string.Empty;
        return false;
    }

    private static bool TryFormatPresent(object? value, CultureInfo culture, out string replacement)
    {
        if (value is not null)
        {
            replacement = FormatValue(value, culture);
            return true;
        }

        replacement = string.Empty;
        return false;
    }

    private static string FormatValue(object? value, CultureInfo culture)
    {
        if (value is null)
        {
            return string.Empty;
        }

        return value is IFormattable formattable
            ? formattable.ToString(null, culture)
            : value.ToString() ?? string.Empty;
    }
}
