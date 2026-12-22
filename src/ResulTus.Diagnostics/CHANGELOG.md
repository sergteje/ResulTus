# ResulTus.Diagnostics changelog

All notable changes to `ResulTus.Diagnostics` are documented in this file.

## [Unreleased]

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
