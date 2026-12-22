// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper;

/// <summary>
/// Marks a top-level, non-static, non-generic partial class whose partial mapping methods are
/// implemented by <c>ResulTus.Mapper.SourceGenerators</c> at compile time.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class MapperAttribute : Attribute
{
}
