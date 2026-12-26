// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper;

/// <summary>
/// Requires every writable target member to be mapped or explicitly ignored. A method setting
/// overrides the mapper setting; disabling it restores the existing mapping behavior.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
public sealed class MapStrictTargetAttribute : Attribute
{
    /// <summary>Initializes the strict target policy.</summary>
    /// <param name="enabled">Whether source exclusions also require an explicit target exclusion.</param>
    public MapStrictTargetAttribute(bool enabled)
    {
        Enabled = enabled;
    }

    /// <summary>Whether strict target coverage is enabled.</summary>
    public bool Enabled { get; }
}
