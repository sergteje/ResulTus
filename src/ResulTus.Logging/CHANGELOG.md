# ResulTus.Logging changelog

All notable changes to `ResulTus.Logging` are documented in this file.

## [Unreleased]

## [1.10.0] - 2026-12-25

### Added

- `ILogger.WithoutResultErrorMessages()` from `ResulTus.Logging` to omit the library-owned
  error message field and default rendered text detail for every result logging overload, while
  preserving the result, its code and type, caller messages and unrelated log entries.

## [1.9.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-logging/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.8.0] - 2026-12-22

### Added

- Typed `Result<TSuccess, TError>` logging overloads taking `Func<TError, Error>` for `LogSuccess`,
  `LogFailure`, `LogError`, `LogWarning`, `LogInformation`, `LogAll` and `LogAll(levelSelector)` on
  synchronous and `Task` sources.
- `ValueTask` logging overloads (`*ValueTaskAsync`) for `Result`, `Result<T>` and
  `Result<TSuccess, TError>`, returning the awaited result untouched.
