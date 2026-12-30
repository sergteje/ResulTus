# ResulTus.Contracts changelog

All notable changes to `ResulTus.Contracts` are documented in this file.

## [Unreleased]

## [1.4.0] - 2026-12-30

### Added

- Opt-in severity report projection from already evaluated contract issues, keeping technical selection and dependency errors blocking.

- Explicit fluent rule identities and dependencies through `WithRuleId` / `DependsOn`, preserving selection, cascade and execution-local outcomes.
- Opt-in fluent validation of selected nested property paths and collection indexes or wildcards, preserving rule sets and per-execution context.

## [1.3.2] - 2026-12-29

### Fixed

- Scope property-dependent condition memoization to each property chain, preserving shared model-only conditions.
- Observe caller cancellation after fluent conditions, callbacks and chain evaluation, including skipped final rules.

## [1.3.1] - 2026-12-28

### Fixed

- Declare the directly used ResulTus core package at its compiled version so a consumer cannot resolve an older core through the published Validation dependency.

## [1.3.0] - 2026-12-28

### Added

- Propagate per-execution context and culture through fluent nested and collection rules while preserving default child rule-set selection.

## [1.2.0] - 2026-12-26

### Added

- Typed per-execution caller data and explicit culture for direct fluent rules through
  `ContractValidationContext<TData>`, `ValidateWithContext` / `ValidateAsyncWithContext` and
  `MustWithContext` / `MustAsyncWithContext`. Existing rule-set selection and invariant defaults are preserved.

## [1.1.1] - 2026-12-25

### Fixed

- Reject nested validation failures without issues.

## [1.1.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-contracts/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.0.0] - 2026-12-24

### Added

- Reflection-free fluent validation: `ContractValidator<T>` with protected `RuleFor`, `RuleForEach`,
  `When`/`Unless`, `RuleSet` and message provider hook; rule builders expose the documented
  FluentValidation-style catalog (`NotEmpty`, `NotNull`, `Length`/`MinimumLength`/`MaximumLength`,
  `EmailAddress`, `Matches`, comparisons/between/`Equal`/`NotEqual`, `Must`/`MustAsync`,
  `IsInEnum`, `IsEnumName`, `PrecisionScale`), modifiers (`WithMessage`, `WithErrorCode`,
  `OverridePropertyName`, `Cascade`) and custom rules (`Custom`/`CustomAsync`).
- Nested validation composition through `SetValidator` (sync, async, fluent/generated, factories),
  `RuleForEach`/`RuleFor` `ChildRules`, parent-prefixed fields and cancellation propagation.
- `RuleSet` selection through `Validate(instance, ruleSets)` and
  `ValidateAsync(instance, cancellationToken, ruleSets)`, plus `ResulTus.Testing` testing helpers
  (`TestValidate`, `TestValidateAsync`, `ShouldHaveValidationErrorFor`, `ShouldNotHaveValidationErrorFor`,
  `ShouldHaveAnyValidationError`, `ShouldNotHaveAnyValidationError`).
- API snapshot and documentation for the fluent rules, default messages/codes, message templates,
  migration map and the Arquitectura migration guide. AOT smoke now exercises a fluent validator.
- Existing `[Contract]` attributes, generated validators, diagnostics and Mediator registration
  remain supported unchanged.

## [0.2.0] - 2026-12-23

### Added

- `IAsyncContractRule<T>` with `ValueTask<ContractRuleOutcome> TryValidateAsync(T value, CancellationToken cancellationToken)`,
  `ContractRuleOutcome` and `IContractAsyncValidator<T>`.
- `ContractRuleAttribute.Inject` to resolve a rule from dependency injection through the generated
  validator constructor.

## [0.1.0] - 2026-12-21

### Added

- `[Contract]` and the validation attributes `[ContractRequired]`, `[ContractMinLength]`,
  `[ContractMaxLength]`, `[ContractRange]`, `[ContractCompare]` (+ `ContractComparison`) and
  `[ContractRule]` (+ `IContractRule<T>`).
- `IContractValidator<T>` returning `Result<T, ValidationErrors>` with
  `ResulTus.Validation.ValidationErrors`.
- Generated validators with nested contract and collection composition, ready for the
  `ResulTus.Contracts.SourceGenerators` package.
