// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Union;

/// <summary>
/// Marks a partial class or record as a closed discriminated union whose nested types are the
/// alternatives. The <c>ResulTus.Union.SourceGenerators</c> generator emits the factories,
/// exhaustive <c>Match</c>, safe access and equality members.
/// </summary>
/// <remarks>
/// On .NET 11 the language ships native <c>union</c> declarations. Use them for plain type
/// alternations; this attribute targets environments without that feature, or unions that need
/// the generated <c>Match</c>/<c>TryGet</c> shape across every target framework.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UnionAttribute : Attribute
{
}
