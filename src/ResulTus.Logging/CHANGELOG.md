# ResulTus.Logging changelog

All notable changes to `ResulTus.Logging` are documented in this file.

## [Unreleased]

## [1.8.0] - 2026-12-22

### Added

- Typed `Result<TSuccess, TError>` logging overloads taking `Func<TError, Error>` for `LogSuccess`,
  `LogFailure`, `LogError`, `LogWarning`, `LogInformation`, `LogAll` and `LogAll(levelSelector)` on
  synchronous and `Task` sources.
- `ValueTask` logging overloads (`*ValueTaskAsync`) for `Result`, `Result<T>` and
  `Result<TSuccess, TError>`, returning the awaited result untouched.
