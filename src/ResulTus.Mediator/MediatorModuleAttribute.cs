// Copyright (c) ResulTus. All rights reserved.

using System;

namespace ResulTus.Mediator;

/// <summary>
/// Assigns mediator components to a compile-time module identified by a non-generic marker type.
/// A component-level assignment takes precedence over its assembly's default.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct,
    Inherited = false, AllowMultiple = false)]
public sealed class MediatorModuleAttribute : Attribute
{
    /// <summary>Assigns the component or assembly to the given module.</summary>
    /// <param name="marker">The non-generic named type identifying the module.</param>
    public MediatorModuleAttribute(Type marker)
    {
        ArgumentNullException.ThrowIfNull(marker);
        Marker = marker;
    }

    /// <summary>Gets the module's marker type.</summary>
    public Type Marker { get; }
}
