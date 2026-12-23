# ResulTus.Contracts changelog

All notable changes to `ResulTus.Contracts` are documented in this file.

## [Unreleased]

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
