// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper;

/// <summary>Opts a creation mapping into Result-returning member conversions.</summary>
/// <remarks>The generator reports unsupported member shapes at compile time.</remarks>
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
public sealed class MapFallibleAttribute : Attribute
{
}
