// Copyright (c) ResulTus. All rights reserved.

using System;

namespace ResulTus.Contracts;

internal static class ContractPropertyPath
{
    internal static string Parse(string? getterExpression)
    {
        int arrow = getterExpression?.IndexOf("=>", StringComparison.Ordinal) ?? -1;
        if (arrow >= 0)
        {
            var parameter = getterExpression![..arrow].Trim();
            if (parameter.StartsWith("static ", StringComparison.Ordinal))
            {
                parameter = parameter[7..].Trim();
            }

            if (parameter.Length >= 2 && parameter[0] == '(' && parameter[^1] == ')')
            {
                parameter = parameter[1..^1].Trim();
            }

            var members = getterExpression[(arrow + 2)..].Split('.');
            for (int i = 0; i < members.Length; i++)
            {
                members[i] = members[i].Trim().TrimEnd('!').TrimEnd().TrimStart('@');
            }

            if (members.Length > 1 && string.Equals(parameter.TrimStart('@'), members[0], StringComparison.Ordinal)
                && Array.TrueForAll(members, IsIdentifier))
            {
                return string.Join(".", members, 1, members.Length - 1);
            }
        }

        throw new ArgumentException(
            $"Cannot infer a property path from '{getterExpression}'. Supply propertyName explicitly.", nameof(getterExpression));
    }

    internal static string Combine(string prefix, string relative)
        => prefix.Length == 0 ? relative : relative.Length == 0 ? prefix : prefix + "." + relative;

    private static bool IsIdentifier(string name)
    {
        if (name.Length == 0 || (name[0] != '_' && !char.IsLetter(name[0])))
        {
            return false;
        }

        foreach (char character in name)
        {
            if (character != '_' && !char.IsLetterOrDigit(character))
            {
                return false;
            }
        }

        return true;
    }
}
