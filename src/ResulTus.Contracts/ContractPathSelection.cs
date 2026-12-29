// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using ResulTus.Validation;

namespace ResulTus.Contracts;

internal enum ContractSelectionMatch
{
    None,
    Descendant,
    Full
}

// Owned by one validation execution only. Paths are copied; matching never touches the model.
internal sealed class ContractPathSelection
{
    private readonly List<Entry> _entries = [];

    internal ContractPathSelection(IReadOnlyList<string> paths)
    {
        if (paths is null || paths.Count == 0)
        {
            ParseErrors = new ValidationErrors([Invalid(string.Empty)]);
            return;
        }

        HashSet<string> distinct = new(StringComparer.Ordinal);
        List<ValidationIssue>? invalid = null;
        foreach (string path in paths)
        {
            if (!TryTokenize(path, allowWildcard: true, out var tokens))
            {
                invalid ??= [];
                invalid.Add(Invalid(path ?? string.Empty));
            }
            else if (distinct.Add(path))
            {
                _entries.Add(new Entry(path, tokens));
            }
        }

        if (invalid is not null)
        {
            ParseErrors = new ValidationErrors(invalid);
        }
    }

    internal ValidationErrors? ParseErrors { get; }

    internal ContractSelectionMatch Match(string path, bool resolve = false)
    {
        if (!TryTokenize(path, allowWildcard: false, out var actual))
        {
            return ContractSelectionMatch.None;
        }

        var match = ContractSelectionMatch.None;
        foreach (var entry in _entries)
        {
            int length = Math.Min(entry.Tokens.Length, actual.Length);
            bool matches = true;
            for (int index = 0; index < length; index++)
            {
                var wanted = entry.Tokens[index];
                var found = actual[index];
                if (!string.Equals(wanted, found, StringComparison.Ordinal)
                    && !(wanted == "[*]" && found.StartsWith('[')))
                {
                    matches = false;
                    break;
                }
            }

            if (!matches)
            {
                continue;
            }

            if (entry.Tokens.Length <= actual.Length)
            {
                match = ContractSelectionMatch.Full;
                if (resolve)
                {
                    entry.Matched = true;
                }
            }
            else if (match == ContractSelectionMatch.None)
            {
                match = ContractSelectionMatch.Descendant;
            }
        }

        return match;
    }

    internal List<ValidationIssue>? UnresolvedIssues()
    {
        List<ValidationIssue>? issues = null;
        foreach (var entry in _entries)
        {
            if (!entry.Matched)
            {
                issues ??= [];
                issues.Add(new ValidationIssue(entry.Path,
                    "The selected property path did not reach a fluent validation rule.", "Contract.SelectionNotFound"));
            }
        }

        return issues;
    }

    private static ValidationIssue Invalid(string path)
        => new(path, "A nonempty canonical property path is required.", "Contract.SelectionInvalid");

    private static bool TryTokenize(string? path, bool allowWildcard, out string[] tokens)
    {
        tokens = [];
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        List<string> parts = [];
        int offset = 0;
        while (offset < path.Length)
        {
            int start = offset;
            if (path[offset] != '_' && !char.IsLetter(path[offset]))
            {
                return false;
            }

            offset++;
            while (offset < path.Length && (path[offset] == '_' || char.IsLetterOrDigit(path[offset])))
            {
                offset++;
            }

            parts.Add(path[start..offset]);
            while (offset < path.Length && path[offset] == '[')
            {
                start = offset++;
                int close = path.IndexOf(']', offset);
                if (close < 0)
                {
                    return false;
                }

                var index = path.AsSpan(offset, close - offset);
                if (!(allowWildcard && index.SequenceEqual("*".AsSpan()))
                    && (!IsAsciiIndex(index) || (index.Length > 1 && index[0] == '0')
                        || !int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
                {
                    return false;
                }

                offset = close + 1;
                parts.Add(path[start..offset]);
            }

            if (offset == path.Length)
            {
                tokens = [.. parts];
                return true;
            }

            if (path[offset++] != '.' || offset == path.Length)
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsAsciiIndex(ReadOnlySpan<char> index)
    {
        if (index.IsEmpty)
        {
            return false;
        }

        foreach (char character in index)
        {
            if (character is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    private sealed class Entry(string path, string[] tokens)
    {
        internal string Path { get; } = path;
        internal string[] Tokens { get; } = tokens;
        internal bool Matched { get; set; }
    }
}
