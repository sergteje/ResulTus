# ResulTus.Extensions changelog

All notable changes to `ResulTus.Extensions` are documented in this file.

## [Unreleased]

## [1.10.0] - 2026-12-26

### Added

- Direct `BindAsync` from synchronous unit and value results to asynchronous unit or value results.
- Explicit `RequireValue` for reference-type nullable successes, with a lazy caller-defined error.

## [1.9.0] - 2026-12-26

### Added

- Typed `Combine` overloads for the ordered tuple or a two-value selector, preserving the first error.
- Synchronous `Select` and three-argument `SelectMany` query-expression support for both value-bearing tiers.

- Result-returning asynchronous recovery for single-error `Result<T>` via `RecoverResultAsync`
  on Task and ValueTask sources. Preserves alternate failures and explicit call-site eligibility
  without changing raw-value recovery overload resolution.

## [1.8.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-extensions/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

