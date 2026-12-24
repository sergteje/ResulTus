// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Globalization;
using System.Text;

namespace ResulTus.Contracts;

internal static class ContractMessageFormatter
{
    internal static string Format(string template, in ContractMessageValues values)
    {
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
                if (TryResolve(token, values, out var replacement))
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

    private static bool TryResolve(string token, in ContractMessageValues values, out string replacement)
    {
        switch (token)
        {
            case "PropertyName":
                replacement = values.PropertyName;
                return true;
            case "PropertyValue":
                replacement = FormatValue(values.PropertyValue);
                return true;
            case "MinLength":
                return TryFormat(values.MinLength, out replacement);
            case "MaxLength":
                return TryFormat(values.MaxLength, out replacement);
            case "TotalLength":
                return TryFormat(values.TotalLength, out replacement);
            case "ComparisonValue":
                return TryFormatPresent(values.ComparisonValue, out replacement);
            case "From":
                return TryFormatPresent(values.From, out replacement);
            case "To":
                return TryFormatPresent(values.To, out replacement);
            case "ExpectedValue":
                return TryFormatPresent(values.ExpectedValue, out replacement);
            case "Precision":
                return TryFormat(values.Precision, out replacement);
            case "Scale":
                return TryFormat(values.Scale, out replacement);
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
            replacement = FormatValue(values.Arguments[argument]);
            return true;
        }

        replacement = string.Empty;
        return false;
    }

    private static bool TryFormat(int? value, out string replacement)
    {
        if (value.HasValue)
        {
            replacement = value.Value.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        replacement = string.Empty;
        return false;
    }

    private static bool TryFormatPresent(object? value, out string replacement)
    {
        if (value is not null)
        {
            replacement = FormatValue(value);
            return true;
        }

        replacement = string.Empty;
        return false;
    }

    private static string FormatValue(object? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        return value is IFormattable formattable
            ? formattable.ToString(null, CultureInfo.InvariantCulture)
            : value.ToString() ?? string.Empty;
    }
}
