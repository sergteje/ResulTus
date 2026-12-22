# ResulTus.Validation.FluentValidation changelog

All notable changes to `ResulTus.Validation.FluentValidation` are documented in this file.

## [Unreleased]

### Added

- `ValidateAll<T>`, `ValidateAllAsync<T>` and `ValidateAllValueTaskAsync<T>` over
  `IEnumerable<IValidator<T>>`, running every validator in order and aggregating all issues into
  one `ValidationErrors` while preserving fields, messages, codes and duplicates. Errors and
  cancellation propagate unchanged; null arguments and null entries are validated up front.
