# ResulTus.Contracts.SourceGenerators — generated contract validators

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Contracts.SourceGenerators?label=nuget)](https://www.nuget.org/packages/ResulTus.Contracts.SourceGenerators)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Contracts.SourceGenerators?label=downloads)](https://www.nuget.org/packages/ResulTus.Contracts.SourceGenerators)

The incremental generator behind `[Contract]` in
[`ResulTus.Contracts`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Contracts/README.md).
For each attributed type it emits a same-namespace `<Type>Validator` implementing
`IContractValidator<Type>`, with `public static readonly <Type>Validator Instance`. A contract with
an `IAsyncContractRule<T>` instead implements `IContractAsyncValidator<Type>` with
`ValidateAsync(instance, cancellationToken)`; a rule marked `Inject = true` is passed through the
generated validator constructor instead of a static `Instance`. No reflection runs at runtime.

## Install

```bash
dotnet add package ResulTus.Contracts
dotnet add package ResulTus.Contracts.SourceGenerators
```

For this release, use `ResulTus.Contracts` 1.3.1 or later as the runtime companion.
The generator remains a compiler-only package and does not inject runtime references.

## Compiler compatibility

Compiler compatibility is separate from application runtime compatibility. This package is built
against Roslyn 5.12.0 and ships `analyzers/dotnet/roslyn5.12/cs/` assets. Use the .NET 11 SDK
(`11.0.x`, Roslyn 5.12 or later) for a supported build, even if your project targets .NET 8–10.
Stock .NET 8, 9 and 10 SDK compilers are not supported for these assets: the compiler may skip
them, resulting in missing source or diagnostics. A custom compiler or Visual Studio configuration
is outside the verified SDK matrix. See the [compiler compatibility guide](https://github.com/sergteje/ResulTus/blob/main/docs/compiler-compatibility.md).

## Usage

```csharp
using ResulTus.Contracts;

[Contract]
public sealed class ContractGeneratedForm
{
    [ContractRequired]
    public string? Name { get; set; }

    [ContractRange(0, 10)]
    public int Level { get; set; }
}
```

```csharp
using ResulTus.Contracts;

var result = ContractGeneratedFormValidator.Instance.Validate(
    new ContractGeneratedForm { Name = "Ann", Level = 3 });
```

Properties, including accessible inherited properties, are evaluated in ordinal name order; every
violation is collected into the `ValidationErrors` returned as the failure of
`Result<T, ValidationErrors>`. Overrides are evaluated as one property slot: the nearest
declaration of each validation attribute kind wins, retaining base rules for undeclared kinds
and all repeatable rules of a kind at that declaration. Inherited comparisons bind in the
attribute's declaring type. Hiding a distinct validated base slot is diagnosed.
Nested `[Contract]` properties and collections of them are validated automatically with
`Property.Child` and `Property[index]` field prefixes.

Floating-point ranges reject NaN. Generated async validators propagate cancellation at entry,
around rule/nested calls and at completion even when a rule ignores its token.

## Top-level generic contracts

A declaration such as `[Contract] public sealed class Envelope<T>` generates
`EnvelopeValidator<T>` with the same type parameters and constraints. Use closed validators
such as `EnvelopeValidator<string>.Instance` or `EnvelopeValidator<int>.Instance`. The usual
sync, async and injected-rule constructor policy is unchanged. Generated types are closed by
the consumer; the generator does not discover closed types at runtime.

A required attribute directly on an unconstrained type parameter checks null (not runtime string
whitespace). Equality works across matching parameter types; ordering requires a declared
comparable constraint. Numeric range and length rules need statically supported property types:
a concrete `List<T>` is supported, a bare type parameter for range or length is diagnosed.
Dependency-free generic child contracts in automatic composition, ref-like shapes or
`allows ref struct` remain unsupported. A parameter name that conflicts with generated members
or locals receives `RESULTCONTRACT001` rather than invalid source.

## Nested contract declarations

A nested annotated type generates a validator next to itself inside the same containing
type, e.g. `Requests.FormValidator.Instance` for `Requests.Form`, or
`Requests<T>.FormValidator<U>.Instance` for `Requests<T>.Form<U>`. All containing
class, struct or record declarations must be partial and accessible (public, internal or
protected internal); the contract itself does not need to be partial. Containing
type parameters and constraints are retained, and validator names and hints distinguish
each enclosing scope and arity. Non-generic nested declarations can participate in
automatic property/collection composition with the existing prefix and cancellation rules.
Dependency-free generic child composition still requires direct use of the closed validator.
An injected child (including a constructed generic child) is composed through an explicit
generated child-validator constructor argument. Parent validators append one argument per
distinct constructed child type, in ordinal property encounter order, after any existing
direct injected-rule arguments. Repeated direct/collection child types reuse the same argument.
The parent has no static Instance. Register the rule and each generated child/parent validator
at compatible scoped lifetimes, or construct the generated validators directly; the generator
never registers or resolves services. The injected child must be accessible and generated in
the same compilation. Constructor cycles and unresolvable construction reported by
RESULTCONTRACT008 must be corrected before generation.

## Diagnostics

| Id | Severity | Meaning |
| --- | --- | --- |
| `RESULTCONTRACT001` | Error | Unsupported contract shape, including a hidden validated base property. The contract must be a non-static, non-ref-like, non-file-local class, record, struct or record struct; nested declarations require accessible partial class/struct/record containers. Dependency-free generic child composition, ref-like type parameter allowances and reserved generated type parameter names are not supported. |
| `RESULTCONTRACT002` | Error | Length rule requires a non-negative value on a string, array or countable collection; MinLength <= MaxLength. |
| `RESULTCONTRACT003` | Error | Range rule requires a numeric property, minimum <= maximum and bounds that fit the type. |
| `RESULTCONTRACT004` | Error | Compare rule requires an existing accessible other property of the same type and `IComparable` for ordering. |
| `RESULTCONTRACT005` | Error | Rule type must be accessible, non-abstract, non-generic, implement `IContractRule<TProperty>` or `IAsyncContractRule<TProperty>`, and have a parameterless constructor (or, with `Inject = true`, be a class with an accessible constructor). |
| `RESULTCONTRACT006` | Error | Generated `<Type>Validator` name collides with an existing type. |
| `RESULTCONTRACT007` | Error | A validation attribute is on a property that is not readable from the generated validator. |
| `RESULTCONTRACT008` | Error | Injected child validator cannot be composed: inaccessible/unavailable validator or injected rule, or cyclic constructor dependency. |

## Related packages

- [`ResulTus.Contracts`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Contracts/README.md)
  — the attributes, rules and validator interfaces this generator reads and implements.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Contracts guide](https://github.com/sergteje/ResulTus/blob/main/docs/contracts.md) — rules,
  comparison operators, custom rules, composition, diagnostics and limitations.

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
