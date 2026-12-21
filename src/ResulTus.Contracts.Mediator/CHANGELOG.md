# ResulTus.Contracts.Mediator changelog

All notable changes to `ResulTus.Contracts.Mediator` are documented in this file.

## [Unreleased]

## [0.1.0] - 2026-12-21

### Added

- Open generic `ContractValidationBehavior<TRequest, TResponse>` discovered by
  `ResulTus.Mediator.SourceGenerators`, running outermost (order `-1000`) with pass-through when no
  validator is registered.
- `IContractValidationFailureMapper<TRequest, TResponse>` and the registration helpers
  `AddContractValidation`, `AddContractResultValidation` and `AddContractTypedResultValidation`.
