# ResulTus.Diagnostics typed results and ValueTask

**Objective.** Extend `ResulTus.Diagnostics` with measurement overloads for the typed result tier
(`Result<TSuccess, TError>`) and for `ValueTask` operations, so a Mediator diagnostics behavior in
Arquitectura can measure typed handlers without manually building `Activity`/`Stopwatch` or
manufacturing an `Error`, and without wrapping `ValueTask` handlers. The typed overloads take a
`Func<TError, Error>` projector to feed the existing bounded tags and structured payloads; the core
contract stays unchanged.
**Branch.** `feat/diagnostics-typed`
**Delivery.** Additive API on the existing `ResulTus.Diagnostics` package (independent SemVer;
release preparation keeps version/baseline handling for the owner). No new dependency or package;
push/PR/merge/release stay with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Diagnostics.Tests/ResulTus.Diagnostics.Tests.csproj -c Release`).

## Specs

**S1 - Compatibility and package.** `ResulTus.Diagnostics` keeps targeting
`net8.0;net9.0;net10.0;net11.0` with trimming/AOT enabled and the same `ResulTus` dependency. All
existing `Result`/`Result<T>`/`Task` overloads, events, activities and metrics keep their signatures
and behavior. The new surface is additive and XML-documented.

**S2 - Typed measurement.** `TimedResult<TSuccess, TError>` is a `readonly record struct` carrying the
untouched `Result<TSuccess, TError>` and the `TimeSpan` elapsed time. `ResultDiagnosticsExtensions`
exposes `Measure<TSuccess, TError>(Func<Result<TSuccess, TError>>, string operationName,
Func<TError, Error> errorSelector)` and `MeasureAsync<TSuccess, TError>(Func<Task<Result<TSuccess,
TError>>>, string operationName, Func<TError, Error> errorSelector)`. The operation runs/awaits
exactly once; `operation`, `operationName` and `errorSelector` are validated before publishing
anything. On success the selector is never invoked and the existing success tags/payload/metrics
(`ErrorType.None`, no code) are published; on failure the projected `Error` supplies the activity
error type/code/status, the completed event's `ErrorType`/`ErrorCode`, and the metric error type.
An exception is recorded as an `ErrorType.Unexpected`/`exception` failure, the exception is rethrown,
and the selector is not invoked. The elapsed time wraps the operation as in the untyped overloads.

**S3 - ValueTask measurement.** `ResultDiagnosticsExtensions` exposes `MeasureValueTaskAsync` for
`Func<ValueTask<Result>>`, `Func<ValueTask<Result<T>>>` and `Func<ValueTask<Result<TSuccess,
TError>>>` (the typed overload takes `operationName` and `errorSelector`). Each returns a
`ValueTask` of the matching timed result, awaits the operation exactly once and applies the same
events, activity, metrics, validation and exception rules as the Task overloads.

**S4 - Metrics without an Error.** `ResultMetrics.RecordOutcome(bool isSuccess, ErrorType errorType,
TimeSpan elapsed)` records the same bounded measurements as the existing overload; on success it
records the success tag and ignores `errorType`, and on failure it indexes the `ErrorType` tag table
directly. The existing `Record(bool isSuccess, Error error, TimeSpan elapsed)` delegates with
`error.Type`, keeping its behavior and allocation profile (no new allocation on success). The new
method is named `RecordOutcome` rather than an overload of `Record` so existing
`Record(isSuccess, default, elapsed)` calls do not become ambiguous.

**S5 - Verification.** Tests cover every new overload through public behavior with the existing
recording observers (events, activity, meter): result/elapsed preservation, operation run once,
typed success without projector invocation, typed failure carrying the projected error in
event/span/metrics, selector not invoked on exceptions, exception rethrow, ValueTask unit/generic/
typed timing and metadata, null operation/name/selector validation, and `Record(ErrorType)` success
and failure tags. The package stays at or above the 90% coverage gate; Release build, full solution
tests, ApiCompat snapshot, SnippetGate and DocFX stay green.

**S6 - Documentation.** `src/ResulTus.Diagnostics/README.md` and `docs/observability.md` document the
typed and `ValueTask` overloads and the `Record(ErrorType)` overload with compiled snippets;
`src/ResulTus.Diagnostics/CHANGELOG.md` and the root `CHANGELOG.md` record the additive change under
`[Unreleased]` (release preparation moves the package section to its version).

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3, S4 | inline | done | 103c0ad |
| T2 | S5 | inline | done | 103c0ad |
| T3 | S5, S6 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-22).** "Vamos" — continue the Arquitectura adoption sequence with
`ResulTus.Diagnostics` after `ResulTus.Logging` 1.8.0 was published; apply the same typed-result
`Func<TError, Error>` projector and `ValueTask` pattern.

**L2 - Implementation decision (2026-12-22).** The new metric helper landed as
`ResultMetrics.RecordOutcome(bool, ErrorType, TimeSpan)` instead of an overload of `Record`: the
overload made the existing `ResultMetrics.Record(isSuccess, default, elapsed)` calls in the suite
and documentation ambiguous (CS0121) because `default` converts to both `Error` and `ErrorType`.
Naming it `RecordOutcome` keeps existing call sites source-compatible while still recording from
`ErrorType` alone.

**L3 - RED/GREEN and verification evidence (2026-12-22).** Test-first: the new typed/ValueTask
diagnostics tests were written first and failed RED as missing-API compile errors (CS1061/CS1501/
CS1503); the implementation made the focused suite GREEN 49/49 on net8/9/10/11. Release build 0
warnings/0 errors; full solution tests green (exit 0); ApiCompat 19/19 with the updated
`ResulTus.Diagnostics` snapshot; `ResulTus.Diagnostics` coverage 98.52% lines (400/406, gate >=90%);
SnippetGate 42 documents/219 blocks; DocFX 0 warnings/0 errors.

**L4 - Release preparation (2026-12-22).** Owner requested generating the new package. `ResulTus.Diagnostics`
moves to `<Version>1.8.0</Version>` with baseline `1.7.0` and the package changelog section
`[1.8.0] - 2026-12-22`; local `dotnet pack` produced the `1.8.0` nupkg/snupkg; release tag
`ResulTus.Diagnostics-v1.8.0`.
