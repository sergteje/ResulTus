# ResulTus.Contracts.SourceGenerators changelog

All notable changes to `ResulTus.Contracts.SourceGenerators` are documented in this file.

## [Unreleased]

## [1.4.0] - 2026-12-30

### Added

- Explicit constructor composition of DI-bearing object and collection child validators, including constructed generic children, with symbol-based reuse, stable generated parameter order and actionable constructor-cycle/accessibility diagnostics.

## [1.3.1] - 2026-12-28

### Fixed

- Verify generated validators against the corrected Contracts 1.3.1 runtime companion; the compiler asset and diagnostics retain their public behavior.

## [1.3.0] - 2026-12-28

### Added

- Generate sibling validators for accessible nested contracts in partial class, struct and record containers, retaining enclosing generic constraints, arity-aware identity and existing top-level naming. Non-generic nested declarations can participate in automatic child composition.

## [1.2.0] - 2026-12-26

### Added

- Top-level generic contract validators with matching type parameters and constraints,
  arity-aware collision diagnostics and deterministic hint names. Generic child composition
  and ref-like constraints remain explicitly unsupported.

## [1.1.1] - 2026-12-25

### Fixed

- Generated range checks reject unordered floating-point values (NaN), including nullable values.
- Generated contracts validate accessible inherited properties, retain unredeclared override rules,
  bind inherited comparisons to their declaring type, and reject ambiguous hidden validated slots.
  Async/injected rule detection follows the same property hierarchy.
- Generated async validators observe cancellation at entry, around rules and nested validation,
  and before returning, even when the last rule does not cooperate with cancellation.

## [1.1.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-contracts-source-generators/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.0.0] - 2026-12-24

### Stabilized

- Aligned with the `ResulTus.Contracts` 1.0.0 validation contract freeze. Attribute generation,
  nested composition, async validators, `RESULTCONTRACT001`-`RESULTCONTRACT008` and
  constructor-injected rules are unchanged.

## [0.2.0] - 2026-12-23

### Added

- Async rule support: contracts with an `IAsyncContractRule<T>` generate an
  `IContractAsyncValidator<T>` with `ValidateAsync(instance, cancellationToken)` running built-in,
  sync and async rules, including nested async contracts.
- Constructor-injected rules (`[ContractRule(typeof(Rule), Inject = true)]`) resolved from DI.
- `RESULTCONTRACT008` for a nested contract that requires injected rules.

## [0.1.0] - 2026-12-21

### Added

- Incremental `ContractGenerator` that emits one reflection-free `<Type>Validator` per `[Contract]`
  type, including built-in rules, comparisons, custom rules and nested contract composition.
- Compile-time diagnostics `RESULTCONTRACT001`-`RESULTCONTRACT007` for invalid shapes and rules.
