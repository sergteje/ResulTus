// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>
/// Marks a top-level, non-static, non-generic class, record, struct or record struct for which
/// <c>ResulTus.Contracts.SourceGenerators</c> emits a reflection-free <c>&lt;Type&gt;Validator</c>.
/// </summary>
/// <remarks>
/// Validation attributes on the type's public or internal properties drive the generated checks.
/// Properties whose type is another <c>[Contract]</c> type (or a collection of one) are validated
/// automatically by composition.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class ContractAttribute : Attribute
{
}
