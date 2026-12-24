---
name: resultus-diagnostics
description: "Trigger: ResulTus.Diagnostics, Measure, TimedResult, ActivitySource, ResultMetrics, ResultDiagnosticsOptions. Trace and measure ResulTus operations."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when timing or tracing operations that return `Result` values, emitting Activity spans, capturing outcome metrics, or configuring diagnostic tags and activity kind.

## Hard Rules

- Timing is opt-in: wrap operations with `Measure` / `MeasureAsync` / `MeasureValueTaskAsync`; ordinary result operations emit nothing.
- `Measure*` runs the operation once, times it and returns `TimedUnitResult`, `TimedResult<T>` or `TimedResult<TSuccess, TError>` carrying `Result` and `Elapsed`.
- Typed results require `Func<TError, Error> errorSelector`; the selector runs only on failure so structured error data maps to `Error`.
- Exceptions thrown by measured operations are recorded as `ErrorType.Unexpected` with code `exception`; cancellation remains control flow.
- Publishers are named `ResulTus`: `ResultDiagnostics.Listener`, `ResultDiagnostics.ActivitySource`, `ResultDiagnostics.SourceName`, and `ResultMetrics.Meter` / `ResultMetrics.MeterName`.
- `ResultDiagnosticsOptions` controls `ActivityKind` (for example `Server`) and custom activity tags; reserved `resul_tus.*` tags cannot be overridden and metrics keep bounded cardinality.
- Metric tags are only `outcome` (success/failure) and `error_type`; never add free-form error codes as metric tags.
- When a result already exists, use `ResultMetrics.Record(isSuccess, error, elapsed)` or `ResultMetrics.RecordOutcome(isSuccess, errorType, elapsed)` instead of re-running the operation.

## Decision Gates

| Need | API |
| --- | --- |
| Time a unit `Result` operation | `Measure(name)` returns `TimedUnitResult` |
| Time `Result<T>` | `Measure<T>(name)` returns `TimedResult<T>` |
| Time typed `Result<TSuccess, TError>` | `Measure<TSuccess, TError>(name, errorSelector)` |
| Async `Task` / `ValueTask` | `MeasureAsync` / `MeasureValueTaskAsync` |
| Subscribe to spans/events | Listen to `ResultDiagnostics.SourceName` or `ResultDiagnostics.Listener` |
| Metrics subscription | Use meter `ResultMetrics.MeterName` (`"ResulTus"`) |
| Configure span kind/tags | Pass `ResultDiagnosticsOptions` to the overload accepting options |

## Execution Steps

1. Choose Measure or MeasureAsync/MeasureValueTaskAsync for the operation shape.
2. Supply the operation name; for typed results supply the error selector.
3. Subscribe with an `ActivityListener` or meter listener only when observability is configured.
4. Use `ResultDiagnosticsOptions` for activity kind and custom tags; avoid high-cardinality tags.
5. For pre-existing results use `ResultMetrics.Record` / `RecordOutcome` with the measured elapsed time.

## Output Contract

Return measured code using the correct result tier/overload and explain which spans/metrics are emitted and which tags are reserved.

## References

No additional local files; this skill is self-contained.
