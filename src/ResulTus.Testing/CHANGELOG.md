# ResulTus.Testing changelog

All notable changes to `ResulTus.Testing` are documented in this file.

## [Unreleased]

## [1.11.0] - 2026-12-28

### Added

- Framework-independent indexed typed-result and validation incident assertions with task support.

## [1.10.1] - 2026-12-25

### Fixed

- Do not report malformed validation failures as successful.

## [1.10.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-testing/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.9.0] - 2026-12-24

### Added

- Contract validation testing helpers: `TestValidate` / `TestValidateAsync` extension methods and
  `ContractTestResult<T>` assertions (`ShouldHaveValidationErrorFor`, `ShouldNotHaveValidationErrorFor`,
  `ShouldHaveAnyValidationError`, `ShouldNotHaveAnyValidationError`) with per-field `WithMessage` and
  `WithErrorCode` assertions and `ContractValidationAssertionException`. The package now references
  `ResulTus.Contracts`.

## [1.8.0] - 2026-12-23

### Added

- Awaited assertion helpers for every tier: `ShouldSucceedAsync`/`ShouldFailAsync` over
  `Task<Result<...>>` and `ValueTask<Result<...>>`, each awaiting its receiver once and applying
  the matching synchronous assertion. Null `Task` receivers throw `ArgumentNullException`; faulted
  or cancelled receivers propagate their own exception.
- Typed error describer: `ShouldSucceed(result, describe)` and the same overloads for `Task` and
  `ValueTask` receivers render the typed error inside the `ResultAssertionException` message, and
  never run on success.
