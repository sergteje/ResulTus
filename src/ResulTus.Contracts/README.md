# ResulTus.Contracts — reflection-free generated and fluent validation for .NET contracts

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Contracts?label=nuget)](https://www.nuget.org/packages/ResulTus.Contracts)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Contracts?label=downloads)](https://www.nuget.org/packages/ResulTus.Contracts)

`ResulTus.Contracts` validates without reflection in two ways: derive from `ContractValidator<T>`
and declare rules in its constructor (a FluentValidation-style fluent API) or mark a class, record
or struct with `[Contract]` and let
[`ResulTus.Contracts.SourceGenerators`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Contracts.SourceGenerators/README.md)
emit a `<Type>Validator` at compile time. Validators return `Result<T, ValidationErrors>`, reusing
`ResulTus.Validation`.

## Install

```bash
dotnet add package ResulTus.Contracts
dotnet add package ResulTus.Contracts.SourceGenerators
```

## Dependencies

[`ResulTus.Validation`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Validation/README.md)
(and through it `ResulTus`) — the `ValidationErrors`, `ValidationIssue` and `Result` types the
generated validators use. The package does not reference FluentValidation or ResulTus.Mediator.

## What you get

| Type | Purpose |
| --- | --- |
| `ContractAttribute` | Marks a top-level class, record, struct or record struct (including supported generic declarations) for generator output. |
| `ContractRequiredAttribute` | Value is not null; strings are not empty or whitespace. |
| `ContractMinLengthAttribute` / `ContractMaxLengthAttribute` | String, array or countable collection length bounds. |
| `ContractRangeAttribute` | Inclusive numeric bounds. |
| `ContractCompareAttribute` + `ContractComparison` | Equality or ordering against another property. |
| `ContractRuleAttribute` + `IContractRule<T>` | Custom synchronous rule type instantiated once per validator; set `Inject = true` to resolve the rule from DI through the generated validator constructor. |
| `IAsyncContractRule<T>` + `ContractRuleOutcome` | Custom asynchronous rule receiving a `CancellationToken` and returning `Valid`/`Invalid(message)`. |
| `ContractValidator<T>` | Fluent constructor-based validator implementing both validator interfaces; rules, conditions, cascades, message modifiers, custom rules, nested `SetValidator`/`ChildRules`, collections via `RuleForEach`, rule sets and message provider hook. |
| `ContractRuleBuilder<T,TProperty>` / `ContractCollectionRuleBuilder<T,TElement>` / `ContractChildRuleBuilder<T>` | Fluent rule builders with the documented rule catalog and default `Contract.<RuleName>` codes. |
| `ContractValidationContext<TData>` | Caller-provided data and read-only culture snapshot for one fluent execution with `ValidateWithContext` / `ValidateAsyncWithContext` and `MustWithContext` / `MustAsyncWithContext`. |
| `ContractRuleContext<T,TProperty>` | Custom rule failure context for `Custom`/`CustomAsync`. |
| `IContractValidator<T>` | `Result<T, ValidationErrors> Validate(T instance)` for contracts without async rules. |
| `IContractAsyncValidator<T>` | `ValueTask<Result<T, ValidationErrors>> ValidateAsync(T instance, CancellationToken cancellationToken)` generated when a contract declares async rules. |

## Usage

```csharp
using ResulTus.Contracts;

[Contract]
public sealed class SignUpForm
{
    [ContractRequired]
    [ContractMinLength(3)]
    public string? Name { get; set; }

    [ContractRange(18, 120)]
    public int Age { get; set; }
}
```

```csharp
using ResulTus.Contracts;

var result = SignUpFormValidator.Instance.Validate(new SignUpForm { Name = "Ann", Age = 30 });
```

A fluent validator uses the same result shape and a familiar FluentValidation-style surface:

```csharp
using ResulTus;
using ResulTus.Contracts;

public sealed class FluentSignUpForm
{
    public string? Name { get; set; }

    public string? Email { get; set; }
}

public sealed class FluentSignUpValidator : ContractValidator<FluentSignUpForm>
{
    public FluentSignUpValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().WithErrorCode("EMAIL_INVALID");
    }
}
```

```csharp
using ResulTus.Contracts;

var fluent = new FluentSignUpValidator().Validate(new FluentSignUpForm { Name = "", Email = "" });
```

Every rule runs and every failure is collected; `ValidationErrors` preserves field, message and
code. The defaults are `Contract.Required`, `Contract.MinLength`, `Contract.MaxLength`,
`Contract.Range`, `Contract.Compare` and `Contract.Rule`, and each attribute accepts `Message` and
`Code` overrides.

A contract with at least one `IAsyncContractRule<T>` generates an `IContractAsyncValidator<T>`
whose `ValidateAsync(instance, cancellationToken)` runs every built-in, synchronous and asynchronous
rule and propagates cancellation. A rule marked `Inject = true` is resolved from dependency
injection through the generated validator constructor. A parent composing injected child rules
accepts the concrete generated child validator through its constructor as well. This is explicit
composition without service registration, lifetime inference or reflection; unresolvable/cyclic
constructor dependencies report `RESULTCONTRACT008`.

## Opt-in severity reports

Project a completed fluent validation result using
`result.ToContractValidationReport(issue => issue.Code == "REVIEW" ? ValidationSeverity.Warning : ValidationSeverity.Error)`
(with `using ResulTus.Validation;`). This works after the existing sync, async, selected and
context validation APIs. Only classified errors block the report; warnings and information
remain visible. SelectionInvalid, SelectionNotFound and DependencyUnavailable remain errors.
The ordinary Result, rule order, cascade and dependencies do not change; skipped rules are not
re-evaluated. Keep the report to present advisory incidents.

The report adapter requires a Validation package containing `ValidationReport.FromResult` and
`ValidationSeverity.Information`. The existing public Validation 1.9.0 does not contain these
additive APIs; the report adapter is not compatible with that minimum.

## Dependent fluent rules

Use `WithRuleId("start")` on a prerequisite and `DependsOn("start")` on a later
rule when it must run only after that prerequisite passes in this execution. Named rules are
ordinal and local to one fluent validator. A failed prerequisite skips the dependent without
duplicating its issues; a selected dependent with a skipped or excluded prerequisite reports
`Contract.DependencyUnavailable` without executing either callback or including excluded
paths. Existing rule order, cascade, context and cancellation remain in effect. See
[the dependency contract](https://github.com/sergteje/ResulTus/blob/main/docs/contracts.md#explicit-rule-dependencies).

## Selective fluent validation

For a PATCH-like form, use `ValidateSelected(instance, ["Address.PostCode", "Lines[0].Sku"])`
instead of full validation. Selecting a parent runs its whole subtree; a leaf runs only that
fluent path. `Lines[*].Sku` selects that field across non-null elements. Paths are ordinal,
canonical member names with zero-based indexes, and duplicate selections are evaluated once.
Malformed, empty or unresolved selections return typed validation issues. Use
`ValidateSelectedAsync` when the validator declares asynchronous rules, and the
`ValidateSelectedWithContext` / `ValidateSelectedAsyncWithContext` variants when it needs caller
data and culture. Existing full validation and validator interfaces are unchanged. See
[the selection contract](https://github.com/sergteje/ResulTus/blob/main/docs/contracts.md#selecting-fluent-property-paths)
for null, opaque child, rule-set and cascade semantics.

## Per-call contextual validation

Use `MustWithContext<TData>` / `MustAsyncWithContext<TData>` for direct property predicates
that need caller data, and `ValidateWithContext` / `ValidateAsyncWithContext` with
`ContractValidationContext<TData>`. The context holds immutable or concurrency-safe data supplied
by the caller and an explicit, read-only culture snapshot for message template replacements.
No context is stored on the validator; the default rule-set and invariant-culture behavior remain
unchanged. An evaluated contextual rule requires a matching typed context. Fluent `ChildRules`, collection child rules and concrete fluent `SetValidator` instance/factory
chains inherit caller data and culture. Children retain their default rule-set selection and independent
condition caches. Generated or arbitrary interface validators do not receive the parent context. See the [Contracts guide](https://github.com/sergteje/ResulTus/blob/main/docs/contracts.md#caller-data-and-explicit-culture).

## Composition

A property whose type is another `[Contract]` (or a collection of one) is validated automatically,
with prefixed fields (`Address.City`, `Lines[0].Sku`). Collection null elements and null nested
values are skipped; nullable and value-struct contracts are supported.

## Boundary with the other validation packages

- `ResulTus.Validation` validates DataAnnotations attributes by reflection and returns the same
  `ValidationErrors`.
- `ResulTus.Validation.FluentValidation` runs an `IValidator<T>` and returns `ValidationErrors`.
- `ResulTus.Contracts` runs generated or fluent, reflection-free validators and composes with the
  same result types. Its documented fluent rule matrix can replace FluentValidation in consumers
  that migrate; see the [migration guide](https://github.com/sergteje/ResulTus/blob/main/docs/contracts-migration.md)
  and [Contracts guide](https://github.com/sergteje/ResulTus/blob/main/docs/contracts.md).

## Related packages

- [`ResulTus.Contracts.SourceGenerators`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Contracts.SourceGenerators/README.md)
  — the `[Contract]` generator (`RESULTCONTRACT001`-`RESULTCONTRACT008`).
- [`ResulTus.Validation`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Validation/README.md)
  — `ValidationErrors` and `ValidationIssue`.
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
