// Copyright (c) ResulTus. All rights reserved.

using System;

namespace ResulTus.Serialization;

/// <summary>Opt-in read policies for the fixed Error JSON object.</summary>
[Flags]
public enum ErrorJsonReadOptions
{
    /// <summary>Keeps the compatible reader: recognized duplicates use the last valid value and unknown members are skipped.</summary>
    None = 0,

    /// <summary>Rejects repeated recognized members (code, message and type), even when their values agree.</summary>
    RejectDuplicateMembers = 1,

    /// <summary>Rejects unrecognized Error object members; otherwise unknown members are skipped.</summary>
    RejectUnknownMembers = 2,
}
