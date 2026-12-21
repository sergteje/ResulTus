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

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2 | inline | done | f45620e |
| T2 | S3, S4, S5 | inline | done | f45620e |
| T3 | S8 | inline | done | f45620e |
| T4 | S6 | inline | done | f45620e |
| T5 | S7, S8 | inline | done | this commit |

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
