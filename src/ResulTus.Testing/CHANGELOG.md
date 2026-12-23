# ResulTus.Testing changelog

All notable changes to `ResulTus.Testing` are documented in this file.

## [Unreleased]

## [1.8.0] - 2026-12-23

### Added

- Awaited assertion helpers for every tier: `ShouldSucceedAsync`/`ShouldFailAsync` over
  `Task<Result<...>>` and `ValueTask<Result<...>>`, each awaiting its receiver once and applying
  the matching synchronous assertion. Null `Task` receivers throw `ArgumentNullException`; faulted
  or cancelled receivers propagate their own exception.
- Typed error describer: `ShouldSucceed(result, describe)` and the same overloads for `Task` and
  `ValueTask` receivers render the typed error inside the `ResultAssertionException` message, and
  never run on success.
