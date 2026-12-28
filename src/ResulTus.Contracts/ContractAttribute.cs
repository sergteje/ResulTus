// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>
/// Marks a non-static, non-ref-like class, record, struct or record struct, optionally generic, for which
/// <c>ResulTus.Contracts.SourceGenerators</c> emits a reflection-free <c>&lt;Type&gt;Validator</c>.
/// </summary>
/// <remarks>
/// Validation attributes on the type's public or internal properties drive the generated checks.
/// Properties whose type is another <c>[Contract]</c> type (or a collection of one) are validated
/// automatically by composition when non-generic and without injected rules. Nested declarations
/// require accessible partial containing class, struct or record declarations.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class ContractAttribute : Attribute
{
}
