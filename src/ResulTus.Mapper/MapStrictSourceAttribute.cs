// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper;

/// <summary>
/// Requires every readable root source member in an object mapping to be consumed or explicitly ignored. A method setting
/// overrides the mapper setting; disabling it restores the existing mapping behavior.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
public sealed class MapStrictSourceAttribute : Attribute
{
    /// <summary>Initializes the strict source policy.</summary>
    /// <param name="enabled">Whether unused readable root source members require an explicit source exclusion.</param>
    public MapStrictSourceAttribute(bool enabled)
    {
        Enabled = enabled;
    }

    /// <summary>Whether strict source coverage is enabled.</summary>
    public bool Enabled { get; }
}
