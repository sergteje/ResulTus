# ResulTus.Diagnostics — opt-in timing and tracing for result operations

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Diagnostics?label=nuget)](https://www.nuget.org/packages/ResulTus.Diagnostics)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Diagnostics?label=downloads)](https://www.nuget.org/packages/ResulTus.Diagnostics)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-dark.png">
  <img src="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-light.png" alt="ResulTus - Make every result count." width="420">
</picture>

This package instruments an operation that produces a
[ResulTus](https://github.com/sergteje/ResulTus) `Result`: it runs the operation once, times it,
publishes a `DiagnosticListener` start/complete pair, starts an `Activity` span and records a
`Meter` outcome counter plus a duration histogram. Every publisher is named `ResulTus`. Nothing is
instrumented unless the caller writes `Measure`, which is what makes the cost opt-in rather than
ambient.

## Install

```bash
dotnet add package ResulTus.Diagnostics
```

## Dependencies

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
  types the measured operations return. It is the only dependency; no tracing or logging framework
  is pulled in.

## What you get

The extension methods cover the unit, generic and typed result tiers, synchronously, over `Task`
and over `ValueTask`:

| Operation | Method | Returns |
| --- | --- | --- |
| `Func<Result>` | `Measure` | `TimedUnitResult` |
| `Func<Result<T>>` | `Measure<T>` | `TimedResult<T>` |
| `Func<Result<TSuccess, TError>>` | `Measure<TSuccess, TError>(name, errorSelector)` | `TimedResult<TSuccess, TError>` |
| `Func<Task<Result>>` | `MeasureAsync` | `Task<TimedUnitResult>` |
| `Func<Task<Result<T>>>` | `MeasureAsync<T>` | `Task<TimedResult<T>>` |
| `Func<Task<Result<TSuccess, TError>>>` | `MeasureAsync<TSuccess, TError>(name, errorSelector)` | `Task<TimedResult<TSuccess, TError>>` |
| `Func<ValueTask<Result>>` | `MeasureValueTaskAsync` | `ValueTask<TimedUnitResult>` |
| `Func<ValueTask<Result<T>>>` | `MeasureValueTaskAsync<T>` | `ValueTask<TimedResult<T>>` |
| `Func<ValueTask<Result<TSuccess, TError>>>` | `MeasureValueTaskAsync<TSuccess, TError>(name, errorSelector)` | `ValueTask<TimedResult<TSuccess, TError>>` |

`TimedUnitResult(Result Result, TimeSpan Elapsed)`, `TimedResult<T>(Result<T> Result, TimeSpan
Elapsed)` and `TimedResult<TSuccess, TError>(Result<TSuccess, TError> Result, TimeSpan Elapsed)` are
`readonly record struct`s, so measuring adds no heap wrapper on top of the operation. Each overload
runs or awaits the operation exactly once and rethrows whatever it throws.

```csharp
using System;
using ResulTus;
using ResulTus.Diagnostics;

Func<Result<int>> fetch = () => Result<int>.Success(42);
TimedResult<int> timed = fetch.Measure("fetch");

// timed.Result.IsSuccess == true
// timed.Elapsed >= TimeSpan.Zero
```

Unit and asynchronous operations use the same shape:

```csharp
using System;
using System.Threading.Tasks;
using ResulTus;
using ResulTus.Diagnostics;

Func<Result> save = () => Result.Success();
TimedUnitResult saved = save.Measure("save");

Func<Task<Result<int>>> load = () => Task.FromResult(Result<int>.Success(7));
TimedResult<int> loaded = await load.MeasureAsync("load");
```

The operation name is not validated beyond being non-`null`; a `null` operation or name throws
`ArgumentNullException` before anything is published.

Typed results supply a `Func<TError, Error>` projector. The operation name comes before the
projector; on success the projector is never invoked, and on failure the projected `Error` feeds
the activity tags/status, the completed event's `ErrorType`/`ErrorCode` and the metric's error-type
tag. The same overloads exist for `Task` and `ValueTask`:

```csharp
using System;
using System.Threading.Tasks;
using ResulTus;
using ResulTus.Diagnostics;

public sealed record DiagnosticRequestError(string Code, string? Message);

Func<Result<int, DiagnosticRequestError>> typedOperation =
    () => Result<int, DiagnosticRequestError>.Failure(new DiagnosticRequestError("MISSING", "gone"));
TimedResult<int, DiagnosticRequestError> typedTimed = typedOperation.Measure(
    "typed-fetch",
    error => Error.NotFound(error.Code, error.Message));

Func<ValueTask<Result<int>>> pendingOperation = () =>
    new ValueTask<Result<int>>(Result<int>.Success(7));
TimedResult<int> pendingTimed = await pendingOperation.MeasureValueTaskAsync("pending-fetch");
```

## Events and spans

Both publishers live on the static `ResultDiagnostics` class — `Listener` and `ActivitySource` —
alongside the name constants `SourceName` (`"ResulTus"`), `OperationStartedEvent` and
`OperationCompletedEvent`. One measured call publishes:

| Event | Payload |
| --- | --- |
| `ResultOperationStarted` | `ResultOperationStarted(string OperationName)` |
| `ResultOperationCompleted` | `ResultOperationCompleted(string OperationName, TimeSpan Elapsed, bool IsSuccess, ErrorType ErrorType, string? ErrorCode)` |

The operation name travels in the payload, not in the event name, so a measured call does not build
a per-call event name string. On success the completed payload carries `ErrorType.None` and a
`null` error code.

The same call starts an `Activity` of kind `Internal` named after the operation. It always sets the
`resul_tus.success` tag; on failure it also sets `resul_tus.error_type` and `resul_tus.error_code`
and an error status carrying the error message, or the code when there is no message. Every
`Measure`, `MeasureAsync` and `MeasureValueTaskAsync` family also has an overload accepting
`ResultDiagnosticsOptions`, which sets the activity kind (for example `ActivityKind.Server`) and
custom tags such as `mediator.request`; custom tags reach only the activity, the reserved
`resul_tus.*` tags overwrite collisions and metrics keep their bounded cardinality. Opt in to
spans by registering an `ActivityListener` that matches `ResultDiagnostics.SourceName`:

```csharp
using System;
using System.Diagnostics;
using ResulTus;
using ResulTus.Diagnostics;

using var listener = new ActivityListener
{
    ShouldListenTo = source => source.Name == ResultDiagnostics.SourceName,
    Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
    ActivityStarted = activity => Console.WriteLine($"started {activity.OperationName}"),
    ActivityStopped = activity => Console.WriteLine($"stopped {activity.OperationName}"),
};
ActivitySource.AddActivityListener(listener);

Func<Result<int>> operation = () => Result<int>.Success(7);
operation.Measure("fetch-products");
```

Nothing is written when nobody listens: the events are published only when the listener is enabled
for that event, and the activity source returns `null` when no listener samples it.

### Suppressing error messages in spans

Pass a cached `ResultDiagnosticsOptions` with `SuppressErrorMessages = true` to any measure
family to keep the span's error status and code/type tags but omit its status description,
including the exception message on a throwing operation. This does not alter the operation,
completed event payload, metric tags, operation name, custom tags, or automatic exception telemetry
from another instrument. The default remains unchanged. Use safe codes and tags and review the
sink's own export policy; a code can contain sensitive data (including the exception type from
`Error.FromException`). See [Observability](../../docs/observability.md) for a combined production
configuration and its relationship to HTTP ProblemDetails policies.

### Exceptions

An operation that throws is recorded as an `ErrorType.Unexpected` failure with the code `exception`
and (unless suppressed) the exception message in the span status, the completed event is published,
and the exception is rethrown. A span
that reported success because the exception escaped the wrapper would be worse than no span at all.

## Metrics

The same measured call reports through a `Meter` named `ResulTus`, versioned after the assembly and
exposed as `ResultMetrics.Meter`. The instruments come from `System.Diagnostics.Metrics`, which ships
with the framework, so subscribing adds no package: one outcome counter and one duration histogram.

| Instrument | Type | Unit | Tags |
| --- | --- | --- | --- |
| `resul_tus.result.outcomes` | `Counter<long>` | `{result}` | `outcome`, plus `error_type` on a failure |
| `resul_tus.result.duration` | `Histogram<double>` | `s` | `outcome`, plus `error_type` on a failure |

`outcome` is exactly `success` or `failure`. `error_type` is the `ErrorType` name — `NotFound`,
`Validation`, `Unexpected`, and the rest — or `Unknown` for an undefined value. Durations are recorded in seconds, which is the unit
OpenTelemetry expects a duration histogram to use.

### The tag set is bounded

Only those two tags exist, and both take their values from a closed set: two outcomes, the ten
`ErrorType` names, and a single `Unknown` fallback. The free-form `Error.Code` is deliberately **not** a tag. A code is chosen by the
caller, so a metric tagged with it creates one time series per distinct code in every collector that
keeps a series per attribute set, and those series are never removed — a handful of counters becomes
an unbounded, permanent memory cost. Per-code detail stays in the spans, which are sampled instead of
aggregated; a dashboard reads the outcome and the error type from the metrics and drills into the
spans when it needs the code.

### Subscribing

With an OpenTelemetry meter provider, add the meter by name:

```text
builder.Services.AddOpenTelemetry().WithMetrics(metrics => metrics.AddMeter("ResulTus"));
```

Without an SDK, a `MeterListener` sees the same measurements:

```csharp
using System;
using System.Diagnostics.Metrics;
using ResulTus;
using ResulTus.Diagnostics;

using var listener = new MeterListener
{
    InstrumentPublished = (instrument, published) =>
    {
        if (instrument.Meter.Name == ResultMetrics.MeterName)
        {
            published.EnableMeasurementEvents(instrument);
        }
    },
};

listener.SetMeasurementEventCallback<long>((instrument, value, tags, state) =>
    Console.WriteLine($"counter {instrument.Name}: +{value} over {tags.Length} tag(s)"));

listener.SetMeasurementEventCallback<double>((instrument, value, tags, state) =>
    Console.WriteLine($"histogram {instrument.Name}: {value}"));

listener.Start();

Func<Result<int>> fetch = () => Result<int>.Success(42);
fetch.Measure("fetch");
```

The measured call reports `counter resul_tus.result.outcomes: +1 over 1 tag(s)` and then
`histogram resul_tus.result.duration: <elapsed seconds>`.

Nothing is exported until a collector subscribes: an instrument discards its measurements when no
listener registered for it, and the tags are built once for the process rather than once per
measurement, so a measured call with no subscriber allocates nothing.

### Recording a result you already hold

`Measure` and `MeasureAsync` record both instruments for you. When the result already exists and only
the timing is yours, `ResultMetrics.Record(bool isSuccess, Error error, TimeSpan elapsed)` makes the
same measurement without an `Activity` or an event:

```csharp
using System;
using System.Diagnostics;
using ResulTus;
using ResulTus.Diagnostics;

var startedAt = Stopwatch.GetTimestamp();
Result<int> loaded = Result<int>.Success(7);
var elapsed = Stopwatch.GetElapsedTime(startedAt);

ResultMetrics.Record(loaded.IsSuccess, default, elapsed);
```

Pass the error on a failure — `ResultMetrics.Record(failed.IsSuccess, error, elapsed)` — and `default`
on a success, where there is no error to classify. The error's `Code` is never recorded either way.
When only the outcome and the `ErrorType` are known, `ResultMetrics.RecordOutcome(isSuccess,
errorType, elapsed)` records the same instruments and ignores the type on success. Undefined
failure categories share the `Unknown` tag rather than creating new metric series.

## Related packages

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — required
  dependency: the core result types.
- [`ResulTus.Logging`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Logging/README.md)
  — the other observability package, writing outcomes as structured `ILogger` fields.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Full documentation on GitHub](https://github.com/sergteje/ResulTus#readme) — contract, guides,
  benchmarks.
- Guides: [observability](https://github.com/sergteje/ResulTus/blob/main/docs/observability.md),
  [error handling](https://github.com/sergteje/ResulTus/blob/main/docs/error-handling.md),
  [core concepts](https://github.com/sergteje/ResulTus/blob/main/docs/core-concepts.md).

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
