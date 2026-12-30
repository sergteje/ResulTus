# ResulTus.Contracts.Mediator changelog

All notable changes to `ResulTus.Contracts.Mediator` are documented in this file.

## [Unreleased]

## [1.3.0] - 2026-12-30

### Added

- Opt-in request-scoped validation selection of fluent RuleSets, property paths, typed context and culture, including ordered selected composites. The unconfigured and legacy validation paths remain unchanged.

## [1.2.1] - 2026-12-28

### Fixed

- Require the corrected Contracts 1.3.1 runtime dependency for ordered composite validation; no public API changes.

## [1.2.0] - 2026-12-28

### Added

- Opt-in ordered composite validator with sequential stop-first or collect-all execution.

## [1.1.1] - 2026-12-25

### Fixed

- Stop the pipeline on failed validation without issues.

## [1.1.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-contracts-mediator/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.0.0] - 2026-12-24

### Stabilized

- Aligned with the `ResulTus.Contracts` 1.0.0 validation contract freeze. Existing synchronous,
  asynchronous, typed-result and validator-type registration helpers are unchanged and work with
  fluent `ContractValidator<T>` implementations and explicit dependency injection.

## [0.2.0] - 2026-12-23

### Added

- `ContractValidationBehavior` resolves `IContractAsyncValidator<TRequest>` and forwards the
  pipeline cancellation token; async validator registration overloads for
  `AddContractValidation`, `AddContractResultValidation` and `AddContractTypedResultValidation`.
- Generic typed-result failure bridge
  `AddContractTypedResultValidation<TRequest, TSuccess, TError>(validator, Func<ValidationErrors, TError>)`
  for sync and async validators, so application-owned errors (such as a request error) need no
  per-request mapper.
- DI-constructed validator registration overloads
  `AddContractValidation<TRequest, TResponse, TValidator>` and
  `AddContractTypedResultValidation<TRequest, TSuccess, TError, TValidator>`.

## [0.1.0] - 2026-12-21

### Added

- Open generic `ContractValidationBehavior<TRequest, TResponse>` discovered by
  `ResulTus.Mediator.SourceGenerators`, running outermost (order `-1000`) with pass-through when no
  validator is registered.
- `IContractValidationFailureMapper<TRequest, TResponse>` and the registration helpers
  `AddContractValidation`, `AddContractResultValidation` and `AddContractTypedResultValidation`.
