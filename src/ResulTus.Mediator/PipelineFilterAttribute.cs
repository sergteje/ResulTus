// Copyright (c) ResulTus. All rights reserved.

using System;

namespace ResulTus.Mediator;

/// <summary>
/// Selects requests for a request or stream pipeline behavior or handler decorator at compile time. The marker may
/// be a non-generic request type, base type, interface, or directly applied attribute type.
/// </summary>
/// <remarks>
/// Multiple inclusion markers are alternatives; exclusion takes precedence. With no inclusion,
/// otherwise compatible requests remain eligible. The same marker cannot be included and
/// excluded on one component. No runtime type inspection is performed.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = true)]
public sealed class PipelineFilterAttribute : Attribute
{
    /// <summary>Includes or excludes requests matching the marker from this pipeline component.</summary>
    /// <param name="marker">The non-generic named marker type.</param>
    /// <param name="include">Whether matching requests should be included or excluded.</param>
    public PipelineFilterAttribute(Type marker, bool include = true)
    {
        ArgumentNullException.ThrowIfNull(marker);
        Marker = marker;
        Include = include;
    }

    /// <summary>Gets the marker type identifying eligible or excluded requests.</summary>
    public Type Marker { get; }

    /// <summary>Gets whether a matching request is included.</summary>
    public bool Include { get; }
}
