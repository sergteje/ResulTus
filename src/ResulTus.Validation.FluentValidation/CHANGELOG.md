# ResulTus.Validation.FluentValidation changelog

All notable changes to `ResulTus.Validation.FluentValidation` are documented in this file.

## [Unreleased]

## [1.11.0] - 2026-12-30

### Added

- Opt-in native severity reports for single or multiple validators, synchronous or asynchronous, retaining order and duplicates without changing ordinary validation results.

## [1.10.1] - 2026-12-29

### Fixed

- Observe caller cancellation at asynchronous validation boundaries, including empty validator sequences, enumeration, selection callbacks and validators that return normally after cancellation.

## [1.10.0] - 2026-12-26

### Added

- Opt-in native FluentValidation ruleset/property selection and fresh root-context data for single and ordered multi-validator sync/async methods. Existing default validation and error projection are unchanged.

## [1.9.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-validation-fluentvalidation/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.8.0] - 2026-12-22

### Added

- `ValidateAll<T>`, `ValidateAllAsync<T>` and `ValidateAllValueTaskAsync<T>` over
  `IEnumerable<IValidator<T>>`, running every validator in order and aggregating all issues into
  one `ValidationErrors` while preserving fields, messages, codes and duplicates. Errors and
  cancellation propagate unchanged; null arguments and null entries are validated up front.
