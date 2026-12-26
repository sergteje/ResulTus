// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Text.Json;

namespace ResulTus.Union.Serialization;

/// <summary>Opt-in read policies for the fixed Option, Either and Union JSON envelopes.</summary>
[Flags]
public enum UnionJsonReadOptions
{
    /// <summary>Keeps compatible reading: last valid recognized duplicates win and unknown members are skipped.</summary>
    None = 0,

    /// <summary>Rejects repeated recognized discriminants and payload members, even when their values agree.</summary>
    RejectDuplicateMembers = 1,

    /// <summary>Rejects a value supplied for Option None; contradictory Either and Union branches are always rejected.</summary>
    RejectContradictoryMembers = 2,

    /// <summary>Rejects unrecognized envelope members instead of skipping them.</summary>
    RejectUnknownMembers = 4,

    /// <summary>Enables duplicate and contradiction validation of recognized members; unknown members remain allowed.</summary>
    Strict = RejectDuplicateMembers | RejectContradictoryMembers,
}

internal static class UnionJsonReadPolicy
{
    internal static void Validate(UnionJsonReadOptions readOptions)
    {
        if ((readOptions & ~(UnionJsonReadOptions.Strict | UnionJsonReadOptions.RejectUnknownMembers)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(readOptions));
        }
    }

    internal static void CheckDuplicate(UnionJsonReadOptions readOptions, bool seen, string propertyName)
    {
        if (seen && (readOptions & UnionJsonReadOptions.RejectDuplicateMembers) != 0)
        {
            throw new JsonException($"Duplicate recognized union member '{propertyName}'.");
        }
    }

    internal static void CheckUnknown(UnionJsonReadOptions readOptions)
    {
        if ((readOptions & UnionJsonReadOptions.RejectUnknownMembers) != 0)
        {
            throw new JsonException("Unrecognized union envelope member.");
        }
    }
}
