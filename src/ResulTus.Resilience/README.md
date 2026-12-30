# ResulTus.Resilience — dependency-free resilience over Result outcomes

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Resilience?label=nuget)](https://www.nuget.org/packages/ResulTus.Resilience)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Resilience?label=downloads)](https://www.nuget.org/packages/ResulTus.Resilience)

`ResulTus.Resilience` provides explicit retry with exponential backoff, per-attempt timeout and
circuit breaker policies (with optional total deadlines) for operations that return `Result`/`Result<T>`/`Result<TSuccess, TError>`.
It is a dependency-free alternative to Polly and similar stateful resilience layers: no external
package, no reflection, cancellation propagated as control flow, and policy failures returned as
typed `Error` values.

## Install

```bash
dotnet add package ResulTus.Resilience
```

## Dependencies

[`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
and error types. The core package adds no Polly or `Microsoft.Extensions.*` reference; the optional
DI package references `Microsoft.Extensions.DependencyInjection.Abstractions` plus the
configuration/options abstractions used by its binding overloads. `TimeProvider` and
`System.Diagnostics` ship with .NET 8+.

## Policies

Build a policy once and reuse it; the configuration is immutable and the circuit breaker state is
thread-safe.

```csharp
using ResulTus;
using ResulTus.Resilience;

var policy = new ResiliencePolicyBuilder()
    .Retry(maxAttempts: 3, baseDelay: TimeSpan.FromMilliseconds(100), maxDelay: TimeSpan.FromSeconds(2))
    .Timeout(TimeSpan.FromSeconds(5))
    .Build();

var outcome = await policy.ExecuteAsync(async cancellationToken =>
{
    await Task.Yield();
    return Result<string>.Success("ok");
});
```

- `Retry(maxAttempts, baseDelay, backoffFactor, maxDelay)`: total attempts, exponential delay
  `min(maxDelay, baseDelay * backoffFactor^(n - 1))`, no delay after the last attempt. Defaults:
  100 ms base, factor 2, max 30 s (or `baseDelay` when larger).
- `OnRetry(Action<RetryAttempt>)`: called once per retry after a transient failure and before the
  delay, with `Attempt` (the 1-based failed attempt), `NextAttempt`, `MaxAttempts`, `Delay` and
  `Error`. For unit and `Result<T>` the `Error` is the failed one; for typed
  `Result<TSuccess, TError>` it is `null` and no projection runs. It never runs on success, for a
  non-transient failure, after the final attempt, for rate-limit or open-circuit rejections, or
  when the operation throws or is canceled; callback exceptions propagate unchanged. Calling
  `OnRetry` again replaces the callback.
- `OnRetry<TError>(Action<RetryAttempt<TError>>)`: typed observer for typed executions whose
  `TError` matches, carrying the failed typed error; other tiers and non-matching typed executions
  keep the untyped observer.
- `Configure(ResilienceOptions)`: applies the non-null values of a `ResilienceOptions` instance;
  every property maps to the matching builder setting and invalid values throw the same
  `ArgumentOutOfRangeException` as the builder.
- `Timeout(timeout)`: per-attempt timeout. Each retry gets a fresh timeout; a timeout becomes
  `ResilienceErrors.Timeout()` (`Resilience.Timeout`).
- `Deadline(deadline)`: one opt-in monotonic operation budget across admission, retries, hedging and execution;
  expiration is terminal (`ResilienceErrors.DeadlineExceeded()`, code `Resilience.DeadlineExceeded`).
  It is independent of the per-attempt timeout.
- `CircuitBreaker(failureThreshold, openDuration)`: opens after consecutive transient failures,
  fails fast with `ResilienceErrors.CircuitOpen()` (`Resilience.CircuitOpen`) while open, and allows
  one half-open probe after the window; a successful or non-transient result closes it, a transient
  failure reopens it.
- `WithTransientClassifier(Func<Error, bool>)`: defaults to `ResilienceErrors.IsTransient`
  (`Timeout` and `Unexpected` are transient).
- `Hedge(maxHedgedAttempts, hedgeDelay)`: runs up to `maxHedgedAttempts` staggered copies inside
  each attempt; the first success wins and cancels the remaining copies.
- `RateLimit(permitLimit, window, queueLimit = 0)`: fixed-window limiter. Up to
  `queueLimit` callers wait for permits in arrival order across windows. Cancelling a wait
  releases its slot. A full or disabled queue rejects overflow immediately with
  `ResilienceErrors.RateLimited()` (`Resilience.RateLimited`). Ordering applies to permit
  grants, not operation completion.
- `WithTelemetry(policyName)`: opt-in in-box `ActivitySource`/`Meter` instrumentation named
  `ResulTus.Resilience` (`Resilience.Execute`, `Resilience.Attempt`, execution/attempt counters and
  a duration histogram); no extra package.
- `WithTimeProvider(TimeProvider)`: deterministic clock for delays, timeouts, deadlines and breaker windows
  (default `TimeProvider.System`).

Register policies in DI with the optional
[`ResulTus.Resilience.DependencyInjection`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Resilience.DependencyInjection/README.md)
package (`AddResiliencePolicy`), which references only the DI abstractions and no Polly.

```csharp
using ResulTus;
using ResulTus.Resilience;

var retries = new List<RetryAttempt>();
var policyWithLogging = new ResiliencePolicyBuilder()
    .Retry(maxAttempts: 3, baseDelay: TimeSpan.FromMilliseconds(100))
    .OnRetry(retries.Add)
    .Build();

Result<string> outcomeWithLogging = await policyWithLogging.ExecuteAsync(_ =>
    Task.FromResult(Result<string>.Failure(Error.Timeout("UPSTREAM_TIMEOUT"))));
```

## Typed results and ValueTask

`ExecuteAsync` accepts `Task`-returning operations (async lambdas included);
`ExecuteValueTaskAsync` accepts `ValueTask`-returning operations. Both return `ValueTask`.

```csharp
using ResulTus;
using ResulTus.Resilience;

var typedPolicy = new ResiliencePolicyBuilder()
    .Retry(maxAttempts: 2, baseDelay: TimeSpan.FromMilliseconds(50))
    .Build();

var typedOutcome = await typedPolicy.ExecuteAsync<string, string>(
    async cancellationToken =>
    {
        await Task.Yield();
        return Result<string, string>.Success("ok");
    },
    policyErrorFactory: error => error.Code,
    isRetryable: error => error == "TRANSIENT");
```

When `isRetryable` is `null`, typed failures are never retried and never count against the circuit
breaker. A supplied classifier receives every failed payload, including null when the error type
permits it. Policy errors (timeout, deadline, rate limit and open circuit) are mapped through `policyErrorFactory`.

## Cancellation and exceptions

Caller cancellation always propagates as `OperationCanceledException`, is never retried and never
becomes a `Result` failure. A returned result is committed at the cancellation check immediately
before classification and breaker bookkeeping. Cancellation already requested at that check wins,
including when a non-cooperative operation returns; cancellation after commitment does not undo
the outcome. Only a per-attempt timeout created by the policy becomes `ResilienceErrors.Timeout`;
an opted-in total deadline becomes `ResilienceErrors.DeadlineExceeded`.
Exceptions thrown by the operation propagate unchanged and are not retried; operations are expected
to return results. A throwing transient classifier also propagates unchanged; in a half-open
probe, the slot is released so a later execution can probe again.

Hedging, per-attempt timeouts and total deadlines can stop waiting even if the operation ignores its token. They
cannot forcibly stop the underlying work; operations must cooperate with cancellation to avoid
continued side effects. The policy observes faults from abandoned tasks. Exceptions thrown by
registrations during internally initiated hedge cleanup cannot replace the winning result, primary
exception or caller cancellation. When telemetry records the attempt, cleanup callback failure is
reported by the `resilience.hedge.cancellation_callback_failed` event without exception text.
Exceptions from the caller's own `CancellationTokenSource.Cancel()` remain with that caller.

## Total deadline (opt-in)

A read operation can use `new ResiliencePolicyBuilder().Retry(3).Timeout(TimeSpan.FromSeconds(5)).Deadline(TimeSpan.FromSeconds(8)).Build()`
to bound the entire operation to an eight-second budget. The remaining deadline caps
retry and stagger delays; expiration during a rate-limit wait removes the waiter. A retry
observer may see a capped planned delay even when no further attempt is admitted. Capped retry
and hedge timers round a fractional remainder up to timer precision to prevent early admission;
the observer still sees the exact planned remainder.
Each physical copy checks the remaining budget before invocation, and a result whose commitment check is at or
after expiration is not accepted. Expiration after commitment does not undo the result. Earlier per-attempt timeouts keep their existing error
and retry behavior; the total deadline is terminal and is never classified or retried by
the same execution. Caller cancellation takes precedence when already observed. An unrelated cancellation propagates
before expiry; once the deadline is observed as expired and the caller has not canceled, the
deadline is terminal. Non-cancellation exceptions propagate unchanged. The
deadline is per execution, not shared between policy instances or requests. A half-open
probe interrupted by the deadline releases its slot without recording that interruption as a transient attempt.

Use this only where the operation can safely abandon its wait, typically idempotent and
cooperative reads. Cancellation is a signal, not proof that asynchronous work has finished,
that an external write rolled back, or that synchronous user code can be interrupted. A
callback already executing can finish or delay returning. Abandoned asynchronous faults
are observed. Deadline failure uses the existing bounded error code in shared-result telemetry;
typed failures retain existing telemetry behavior without projecting arbitrary payloads.

## Time bounds

Retry base and maximum delays, per-attempt timeout, total deadline, hedge delay and a rate-limit window with a
waiting queue are limited to 4,294,967,294 ms (the .NET timer limit). The builder and options
registration reject out-of-range values before execution. Timer scheduling has millisecond
precision; a deadline timer and queued rate-limit wait round a positive remainder up to the next millisecond.
Circuit-open and rate-limit windows use monotonic timestamps, independent of UTC corrections.
Circuit-open and fail-fast rate-limit windows are not timer-backed and accept any positive `TimeSpan`.

## Limitations

- Covers retry, exponential backoff, per-attempt timeout, total deadline, circuit breaker, hedging, fixed-window
  rate limiting, in-box telemetry and optional DI registration; concurrency limiting, bulkhead
  isolation and third-party telemetry exporters are out of scope for the package.
- Recovery/fallback stays in `ResulTus.Extensions.Recover`.
- No performance claim is made; the policy is an async state machine plus the configured
  timers, rate limiter, circuit state and optional telemetry.
- Cancellation during a half-open probe releases the probe slot without closing or counting it;
  hedging copies are cancelled internally without affecting the caller token.

## Related packages

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
  types and `Error`.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Resilience guide](https://github.com/sergteje/ResulTus/blob/main/docs/resilience.md) — policies,
  typed results, cancellation, exceptions and limitations.

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
