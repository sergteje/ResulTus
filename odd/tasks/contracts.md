# ResulTus.Contracts

**Objective.** Second phase of the ecosystem roadmap (`ECOSYSTEM.md` §4.2): compile-time generated
validation for annotated contracts. Runtime attributes and validator interfaces live in
`ResulTus.Contracts`; an incremental generator in `ResulTus.Contracts.SourceGenerators` emits one
reflection-free validator per `[Contract]` type, returning
`Result<T, ValidationErrors>` reusing `ResulTus.Validation`. It does not duplicate DataAnnotations
(`ResulTus.Validation`), FluentValidation (`ResulTus.Validation.FluentValidation`) or the mediator,
and keeps validation independent of Mediator.
**Branch.** `feat/contracts`
**Delivery.** New package with independent SemVer (`0.1.0` initial, baseline empty until first
release), its own `CHANGELOG.md`, tests, API snapshot, docs and gates; push/PR and release stay
with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Contracts.Tests/ResulTus.Contracts.Tests.csproj -c Release`).

## Specs

**S1 - Packages and dependencies.** `src/ResulTus.Contracts` multi-targets
`net8.0;net9.0;net10.0;net11.0`, has its own `README.md`, `CHANGELOG.md`, `<Version>0.1.0</Version>`
and an empty `<PackageValidationBaselineVersion>`, and references `ResulTus.Validation` (and
transitively `ResulTus`) for `ValidationIssue`, `ValidationErrors` and `Result`. It adds no
FluentValidation or Mediator reference. `src/ResulTus.Contracts.SourceGenerators` is a
`netstandard2.0` Roslyn component packed under `analyzers/dotnet/roslyn5.12/cs/`, with its own
version `0.1.0`.

**S2 - Attributes and contracts.** `[Contract]` marks a top-level, non-static, non-generic class,
record, struct or record struct. Property attributes (`AttributeTargets.Property`):
`[ContractRequired]`, `[ContractMinLength(int)]`, `[ContractMaxLength(int)]`,
`[ContractRange(int minimum, int maximum)]`,
`[ContractCompare(string otherProperty, ContractComparison comparison = Equal)]` and
`[ContractRule(Type ruleType)]`, each with optional `Message` and `Code` properties.
`ContractComparison` is `Equal`, `NotEqual`, `LessThan`, `LessThanOrEqual`, `GreaterThan`,
`GreaterThanOrEqual`. `IContractRule<in T>` exposes
`bool TryValidate(T value, out string? errorMessage)`; `IContractValidator<T>` exposes
`Result<T, ValidationErrors> Validate(T instance)`.

**S3 - Generated validator.** For each `[Contract] Type`, the generator emits a same-namespace
`<Type>Validator` (accessibility matching the contract) with `public static readonly
<Type>Validator Instance`, implementing `IContractValidator<Type>`. `Validate`:
- for reference contracts, throws `ArgumentNullException` when `instance` is null;
- evaluates declared accessible properties in ordinal name order, calling each getter once;
- collects every violation into a `List<ValidationIssue>` and returns
  `Result<Type, ValidationErrors>.Success(instance)` when empty or `.Failure(new
  ValidationErrors(issues))` otherwise;
- `[ContractRequired]`: fails on null; for string also on empty/whitespace;
- `[ContractMinLength]`/`[ContractMaxLength]`: evaluate non-null strings by `Length`, arrays by
  `Length`, countable collections by `Count`; skipped when the value is null;
- `[ContractRange]`: fails when the numeric value is outside `[minimum, maximum]`; nullable value
  types are checked only when they have a value;
- `[ContractCompare]`: evaluates the other property once; equality uses
  `EqualityComparer<T>.Default`, ordering uses `Comparer<T>.Default.Compare`;
- `[ContractRule]`: instantiates the rule type once in a static field and calls `TryValidate`; a
  null message falls back to the attribute `Message` or `"The value is invalid."`;
- default codes `Contract.Required`, `Contract.MinLength`, `Contract.MaxLength`, `Contract.Range`,
  `Contract.Compare`, `Contract.Rule`; default messages are fixed English strings; attribute
  `Message`/`Code` override them. No reflection runs at runtime.

**S4 - Composition and collections.** A property whose type is itself a `[Contract]` (direct,
nullable or value struct) composes its `<Type>Validator.Instance` when the value is present (always
for non-nullable value types). A collection property whose element type is a `[Contract]` validates
each non-null element in enumeration order with field prefix `Property[index]`. Nested issues are
prefixed `Property.Child` (or `Property` for an object-level empty field); null elements and null
nested values are skipped. Collection length attributes apply to the collection itself. Cyclic
object graphs are documented as unsupported.

**S5 - Generator diagnostics and determinism.** Diagnostics:
`RESULTCONTRACT001` contract shape (top-level, non-static, non-generic class/record/struct/record
struct), `RESULTCONTRACT002` length attribute (non-negative, counted/string type, MinLength <=
MaxLength), `RESULTCONTRACT003` range attribute (numeric property, minimum <= maximum, non-negative
minimum for unsigned), `RESULTCONTRACT004` compare attribute (existing accessible other property,
distinct, compatible type, `IComparable` for ordering), `RESULTCONTRACT005` rule type (accessible,
non-abstract, non-generic, parameterless constructor, implements `IContractRule<TProperty>`),
`RESULTCONTRACT006` generated validator name collision, `RESULTCONTRACT007` validation attribute on
a non-public/non-internal property. The pipeline is incremental and value-equatable (rendered model
text and diagnostics without symbol references), the generated text is deterministic across runs,
carries `// <auto-generated/>`, `#pragma warning disable CS1591` and `#nullable enable`, and uses
only fully qualified names.

**S6 - Integration gates.** Solution entries for runtime, generator and tests; test project with a
Roslyn harness; `tests/ResulTus.Contracts.Tests`; API snapshot `ResulTus.Contracts.txt` through the
`ApiSnapshot` tool mapping and ApiCompat reference; coverage gate entry ≥90%; DocFX scope includes
`ResulTus.Contracts` and excludes the generator; `DocfxSiteConfigTests` updated for the added
library; SnippetGate treats the generator as an analyzer; root README EN/ES package and guide rows
at parity; AotSmoke exercises generated contract validation under trimming/Native AOT.

**S7 - Documentation.** `docs/contracts.md` guide (install, boundary with DataAnnotations and
FluentValidation, attributes, generated validator, comparison rules, custom rules, composition and
collections, diagnostics, limitations, AOT) with compiled fences; package READMEs for runtime and
generator; CHANGELOGs with `## [0.1.0]`; root README tables; `ECOSYSTEM.md` status.

**S8 - Verification.** Tests cover each rule through public behaviour: generated validator success
and failure results, issue fields/messages/codes and order, every attribute, every comparison
operator, custom rules, nested contracts and collections, struct and internal contracts, all
diagnostics, deterministic output and absence of reflection tokens; full Release build/tests,
ApiCompat, coverage, SnippetGate, DocFX, pack and trimmed AotSmoke stay green.

**S9 - Optional Mediator integration.** `src/ResulTus.Contracts.Mediator` (0.1.0, independent
SemVer, references `ResulTus.Contracts`, `ResulTus.Mediator` and the DI abstractions) provides an
auto-discovered open generic `ContractValidationBehavior<TRequest, TResponse>` implementing
`IPipelineBehavior<TRequest, TResponse>` with order `-1000` (outermost). It resolves
`IContractValidator<TRequest>` and `IContractValidationFailureMapper<TRequest, TResponse>` from the
service provider without reflection: no registered validator passes through to `next`; a registered
validator with no mapper fails with a clear `InvalidOperationException`; an invalid request
short-circuits with the mapped failure and a valid request calls `next`. Registration helpers:
`AddContractValidation<TRequest, TResponse>(validator, Func<ValidationErrors, TResponse>)`,
`AddContractResultValidation<TRequest, TSuccess>(validator, errorCode = "Validation.Failed")` for
`IRequest<Result<TSuccess>>`, and
`AddContractTypedResultValidation<TRequest, TSuccess>(validator)` for
`IRequest<Result<TSuccess, ValidationErrors>>`. `ResulTus.Contracts` stays independent of Mediator.

**S10 - Mediator integration gates and docs.** The integration package is wired into the solution,
API snapshot `ResulTus.Contracts.Mediator.txt` through `ApiSnapshot`/ApiCompat, coverage gate at
≥90%, DocFX scope, `SnippetGate` docs/READMEs and AotSmoke (contract request validated through the
generated mediator under trimming/Native AOT). Tests cover the behavior (pass-through, success,
short-circuit, missing mapper), each registration helper and an end-to-end compilation where both
source generators emit the validator and the mediator dispatcher. `docs/contracts.md` documents
the integration, and the package has its own `README.md` and `CHANGELOG.md` with `[0.1.0]`.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2 | inline | done | f45620e |
| T2 | S3, S4, S5 | inline | done | f45620e |
| T3 | S8 | inline | done | f45620e |
| T4 | S6 | inline | done | f45620e |
| T5 | S7, S8 | inline | done | this commit |
| T6 | S9 | inline | done | fce5267 |
| T7 | S10 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-21).** "Adelante" — publish `ResulTus.Union` and
`ResulTus.Union.SourceGenerators` 0.1.0 (both Release workflows succeeded) and start the next
roadmap phase, `ResulTus.Contracts`.

**L2 - Union release (2026-12-21).** Tags `ResulTus.Union-v0.1.0` and
`ResulTus.Union.SourceGenerators-v0.1.0` pushed to `main` (`579baf9`); both Release workflows
completed successfully and published the packages.

**L3 - Contracts verification evidence (2026-12-21).** Release build 0 warnings/0 errors; full
solution tests green with `ResulTus.Contracts.Tests` 38/38 on net8/9/10/11; ApiCompat 14/14;
`ResulTus.Contracts` coverage 100% lines (90/90, gate >=90%); SnippetGate 33 docs/177 blocks; DocFX
0 warnings/0 errors; `dotnet pack` produced `ResulTus.Contracts.0.1.0` nupkg/snupkg and
`ResulTus.Contracts.SourceGenerators.0.1.0` nupkg; AotSmoke trimmed publish and run passed including
generated contract validation. Local Native AOT publish link is blocked by the host's missing
`advapi32.lib`; CI `windows-latest` covers it.

**L4 - Owner request (2026-12-21).** "Integración con mediator". Add the optional
`ResulTus.Contracts.Mediator` package: auto-discovered validation behavior, DI registration helpers
and end-to-end generated mediator coverage; keep `ResulTus.Contracts` Mediator-free.

**L5 - Mediator integration verification evidence (2026-12-21).** Release build 0 warnings/0
errors; full solution tests green with `ResulTus.Contracts.Mediator.Tests` 9/9 on net8/9/10/11,
including an end-to-end compilation where both source generators emit the validator and the
mediator dispatcher and the generated behavior short-circuits invalid requests; ApiCompat 15/15;
`ResulTus.Contracts.Mediator` coverage 100% lines (72/72, gate >=90%); SnippetGate 34 docs/181
blocks; DocFX 0 warnings/0 errors; `dotnet pack` produced `ResulTus.Contracts.Mediator.0.1.0`
nupkg/snupkg; AotSmoke trimmed publish and run passed including the mediator contract request.
Local Native AOT link remains blocked by the host's missing `advapi32.lib`; CI covers it.
