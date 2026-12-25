# ResulTus.Diagnostics changelog

All notable changes to `ResulTus.Diagnostics` are documented in this file.

## [Unreleased]

## [1.11.1] - 2026-12-25

### Fixed

- Remove reserved activity error tags on success, even when custom options supplied them, without
  changing custom nonreserved tags or failure outcomes.

## [1.11.0] - 2026-12-25

### Added

- Opt-in `ResultDiagnosticsOptions.SuppressErrorMessages` to omit the library-generated activity
  error status description for returned failures and thrown exceptions, without changing outcomes,
  event payloads, codes or metrics.

### Fixed

- Record undefined `ErrorType` values with a single bounded `Unknown` metric tag, without
  changing the tags of defined values or successful outcomes.

## [1.10.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-diagnostics/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.9.0] - 2026-12-23

### Added

- `ResultDiagnosticsOptions` with `ActivityKind` and custom tags, plus overloads for `Measure`,
  `MeasureAsync` and `MeasureValueTaskAsync` across the unit, generic and typed tiers.

## [1.8.0] - 2026-12-22

### Added

- Typed `Result<TSuccess, TError>` measurement overloads taking `Func<TError, Error>` for
  `Measure`/`MeasureAsync`/`MeasureValueTaskAsync`, with projected errors feeding events, activity
  tags/status and metrics.
- `MeasureValueTaskAsync` overloads for unit, generic and typed operations, awaiting once and
  returning the timed result.
- `TimedResult<TSuccess, TError>` readonly record struct.
- `ResultMetrics.RecordOutcome(bool isSuccess, ErrorType errorType, TimeSpan elapsed)` for recording
  the bounded metrics from an outcome and error type without an `Error` value.
