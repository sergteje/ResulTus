// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper;

/// <summary>
/// Marks a helper method on a <see cref="MapperAttribute"/> class as a custom conversion used when
/// its parameter type maps to its return type.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
public sealed class MapConverterAttribute : Attribute
{
}
