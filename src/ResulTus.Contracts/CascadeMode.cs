// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>Controls whether validation continues after a failure.</summary>
public enum CascadeMode
{
    /// <summary>Collect all failures at this level.</summary>
    Continue,

    /// <summary>Stop checking subsequent rules or chains at this level.</summary>
    Stop,
}
