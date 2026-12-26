// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper;

/// <summary>
/// Skips assignments whose source member is null when mapping into an existing destination.
/// This attribute is only valid on a two-parameter, void-returning update method.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class MapSkipNullAttribute : Attribute
{
}
