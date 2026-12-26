// Copyright (c) ResulTus. All rights reserved.

using System;

namespace ResulTus.Mediator;

/// <summary>
/// Opts the current composition root into compile-time selection of marked mediator components.
/// At least one inclusion enables an allowlist; exclusion-only selection keeps other modules.
/// Unmarked components always remain eligible.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = true)]
public sealed class MediatorModuleSelectionAttribute : Attribute
{
    /// <summary>Includes or excludes the given module in the current assembly's dispatcher.</summary>
    /// <param name="marker">The non-generic named type identifying the module.</param>
    /// <param name="include">Whether the module is included; use <c>false</c> to exclude it.</param>
    public MediatorModuleSelectionAttribute(Type marker, bool include = true)
    {
        ArgumentNullException.ThrowIfNull(marker);
        Marker = marker;
        Include = include;
    }

    /// <summary>Gets the module's marker type.</summary>
    public Type Marker { get; }

    /// <summary>Gets whether the module is included.</summary>
    public bool Include { get; }
}
