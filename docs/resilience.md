# Resilience

`ResulTus.Resilience` adds dependency-free resilience policies for operations that return a ResulTus
`Result`: retry with exponential backoff, per-attempt timeout, a circuit breaker and transient error
classification. It is an in-house alternative to Polly and similar stateful layers, with no
external package reference, no reflection, cancellation propagated as control flow, and policy
failures returned as typed `Error` values.

Recovery and fallback stay in `ResulTus.Extensions` (`Recover`); this package does not duplicate
them.

## Install

```bash
dotnet add package ResulTus.Resilience
```

## Dependencies

`ResulTus` — the result and error types. `TimeProvider` and `System.Diagnostics` ship with .NET 8+.
The core package adds no Polly or `Microsoft.Extensions.*` reference; the optional DI package uses
only `Microsoft.Extensions.DependencyInjection.Abstractions`.

## Building a policy

`ResiliencePolicyBuilder` configures the policy; `Build()` snapshots the configuration and creates
fresh circuit breaker state. One built policy is immutable apart from the thread-safe breaker state,
so it can be shared across calls.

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

`ExecuteAsync` accepts `Task`-returning operations (including async lambdas) and returns a
`ValueTask`. `ExecuteValueTaskAsync` accepts `ValueTask`-returning operations directly:

```csharp
using ResulTus;
using ResulTus.Resilience;

var valueTaskPolicy = new ResiliencePolicyBuilder().Build();
var directOutcome = await valueTaskPolicy.ExecuteValueTaskAsync(
    _ => new ValueTask<Result<int>>(Result<int>.Success(7)),
    CancellationToken.None);
```

## Policies

### Retry and exponential backoff

`Retry(maxAttempts, baseDelay, backoffFactor, maxDelay)` configures the total attempts (including
the first). After attempt `n` fails transiently and attempts remain, the policy waits
`min(maxDelay, baseDelay * backoffFactor^(n - 1))` and retries. No delay follows the last attempt,
and non-transient failures are never retried. Defaults: 100 ms base delay, factor 2, 30 s cap (or
`baseDelay` when larger). Invalid options fail fast when configured.

### Observing retries

`OnRetry(Action<RetryAttempt>)` registers a callback that runs once per retry after a transient
failure with attempts remaining and before the delay. `RetryAttempt` carries `Attempt` (the 1-based
attempt that just failed), `NextAttempt`, `MaxAttempts`, `Delay` and `Error`. For the unit and
`Result<T>` tiers `Error` is the failed error; for typed `Result<TSuccess, TError>` executions
`Error` is `null` and no projection runs. It is not invoked on success, for non-transient
failures, after the final attempt, for rate-limit or open-circuit rejections, or when the operation
throws or is canceled. Exceptions thrown by the callback propagate unchanged and the delay is not
awaited; calling `OnRetry` again replaces the callback.

`OnRetry<TError>(Action<RetryAttempt<TError>>)` registers a typed observer for typed executions
whose `TError` matches; it receives `RetryAttempt<TError>` with the failed typed error, while other
tiers and non-matching typed executions keep using the untyped observer. `Configure(ResilienceOptions)`
applies a nullable-options object to the builder (and is the same mapping used by the DI options
and configuration-section overloads).

```csharp
using ResulTus;
using ResulTus.Resilience;

var retries = new List<RetryAttempt>();
var observedPolicy = new ResiliencePolicyBuilder()
    .Retry(maxAttempts: 3, baseDelay: TimeSpan.FromMilliseconds(100))
    .OnRetry(retries.Add)
    .Build();

Result<string> observedOutcome = await observedPolicy.ExecuteAsync(_ =>
    Task.FromResult(Result<string>.Failure(Error.Timeout("UPSTREAM_TIMEOUT"))));
```

### Transient classification

`WithTransientClassifier(Func<Error, bool>)` decides which failures are retried and count against
the circuit breaker. The default is `ResilienceErrors.IsTransient`, which treats `ErrorType.Timeout`
and `ErrorType.Unexpected` as transient; `Validation`, `NotFound`, `Conflict`, `Unauthorized`,
`Forbidden`, `Cancelled` and `Failure` are permanent. Non-transient failures are returned as-is and
reset the circuit breaker's consecutive failure count.

### Per-attempt timeout

`Timeout(timeout)` bounds each attempt with a timer created from `TimeProvider`. The operation
receives a token linked to the caller token and the timeout; a timeout returns
`ResilienceErrors.Timeout()` (`ErrorType.Timeout`, code `Resilience.Timeout`). Retries get a fresh
timeout. The timeout is enforced with `WaitAsync`, so an operation that ignores its token is still
abandoned at the boundary.

### Total deadline

`Deadline(deadline)` is an explicit, per-execution monotonic budget. It begins before admission,
includes rate-limit waiting, retry backoff, hedging and physical copy execution, and caps retry and
hedge delays to remaining time. It does not change `Timeout(timeout)`, whose local expiry can still
be classified and retried if the total budget remains. A result whose commitment check is at or beyond the total boundary is
not accepted; expiry after commitment does not undo the result. the terminal `ResilienceErrors.DeadlineExceeded()` uses `ErrorType.Timeout` and the
stable code `Resilience.DeadlineExceeded`. The current execution does not pass that error through
its retry classifier or breaker as an attempt failure. External cancellation observed at the
boundary wins and propagates `OperationCanceledException`. An unrelated cancellation propagates before
expiry; once the deadline is observed as expired (and caller cancellation is absent), that terminal
outcome takes precedence. Non-cancellation exceptions propagate unchanged. An interrupted half-open probe is
released. The typed policy error factory maps the terminal deadline once. A retry observer may
receive a capped planned delay that uses up the remaining time without another attempt. Capped retry
and hedge timers round a fractional remainder up to timer precision so a truncated timer cannot
admit a physical attempt earlier than the planned delay; the observer sees the exact planned remainder.

```csharp
using ResulTus;
using ResulTus.Resilience;

var boundedRead = new ResiliencePolicyBuilder()
    .Retry(3)
    .Timeout(TimeSpan.FromSeconds(5))
    .Deadline(TimeSpan.FromSeconds(8))
    .Build();
var read = await boundedRead.ExecuteValueTaskAsync(_ => ValueTask.FromResult(Result<int>.Success(42)));
```

The linked cancellation token is passed to the operation, and abandoned asynchronous work is
observed for late faults. This bounds a cancellable/asynchronous wait, not the physical lifetime
of non-cooperative work. Synchronous delegates or already-running callbacks cannot be preempted.
Use it only where it is safe to abandon waiting: do not infer rollback, completion or idempotency
for a write. `ResilienceOptions.Deadline` is nullable and independent of `Timeout`; both use the same
validated timer range. The existing default is no deadline. Shared-result telemetry uses the
existing error code dimension and typed telemetry remains unchanged (no arbitrary payload projection).

### Circuit breaker

`CircuitBreaker(failureThreshold, openDuration)` opens after that many consecutive transient
failures. While open, calls fail fast with `ResilienceErrors.CircuitOpen()` (`ErrorType.Failure`,
code `Resilience.CircuitOpen`) without invoking the operation until `openDuration` elapses measured
through `TimeProvider`. The first call after the window is a single half-open probe:

- success or a non-transient failure closes the circuit and resets the failure count;
- a transient failure reopens it for another `openDuration`;
- concurrent callers during the probe fail fast;
- cancellation or an exception during the probe releases the probe slot without closing or counting
  it;
- completions from a previous closed epoch are ignored through a generation counter.

## Typed results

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

The typed overload takes `policyErrorFactory` to map a policy error (timeout, rate limit or open
circuit) to `TError`, and an optional `isRetryable` classifier. When `isRetryable` is `null`, typed
failures are neither retried nor counted by the circuit breaker. A supplied classifier receives every
failed payload, including null when the error type permits it.

## Hedging

`Hedge(maxHedgedAttempts, hedgeDelay)` runs up to `maxHedgedAttempts` copies of the operation
inside each retry round, staggered by `hedgeDelay` through `TimeProvider` while earlier copies are
pending. The first successful result wins and cancels the remaining copies through an internal
linked token; when every copy fails, the failure of the last copy to complete is returned. A copy
that throws a non-cancellation exception cancels the remaining copies and propagates; caller
cancellation propagates. Each copy gets its own per-attempt timeout, and retry/circuit breaker
observe the hedging round outcome. If a cancellation callback throws during internally initiated
hedge cleanup, the selected outcome is preserved and every abandoned copy is still observed.
With attempt telemetry enabled, `resilience.hedge.cancellation_callback_failed` is recorded as a
bounded event without exposing exception text. Exceptions directly from the caller's own
`CancellationTokenSource.Cancel()` remain with the caller.

```csharp
using ResulTus;
using ResulTus.Resilience;

var hedgedPolicy = new ResiliencePolicyBuilder()
    .Hedge(maxHedgedAttempts: 2, hedgeDelay: TimeSpan.FromMilliseconds(50))
    .Build();

var hedgedOutcome = await hedgedPolicy.ExecuteAsync(async cancellationToken =>
{
    await Task.Yield();
    return Result<string>.Success("ok");
});
```

## Rate limiting

`RateLimit(permitLimit, window, queueLimit = 0)` allows at most `permitLimit` starts per fixed
`window`. Up to `queueLimit` callers wait for the next window through `TimeProvider`; a caller that
cannot be queued fails fast with `ResilienceErrors.RateLimited()` (`Resilience.RateLimited`,
`ErrorType.Failure`) without invoking the operation or touching the circuit breaker. Cancellation
while queued removes the waiter and propagates. A permit is acquired once per retry round and
hedged copies share it.

```csharp
using ResulTus;
using ResulTus.Resilience;

var limitedPolicy = new ResiliencePolicyBuilder()
    .RateLimit(permitLimit: 100, window: TimeSpan.FromSeconds(1), queueLimit: 10)
    .Build();

var limitedOutcome = await limitedPolicy.ExecuteAsync(async cancellationToken =>
{
    await Task.Yield();
    return Result<string>.Success("ok");
});
```

## Telemetry

`WithTelemetry(policyName)` opts into in-box `System.Diagnostics` telemetry with no extra package.
Each execution opens an `ActivitySource` activity `Resilience.Execute` (source
`ResulTus.Resilience`) with tags `resilience.policy`, `resilience.outcome`
(`success`/`failure`/`canceled`), `resilience.attempts` and, for `Error` failures,
`resilience.error.code` and `resilience.error.type`; each retry round opens `Resilience.Attempt`
with `resilience.policy`, `resilience.attempt` and `resilience.outcome`. A `Meter` named
`ResulTus.Resilience` records the `resilience.executions` and `resilience.attempts` counters and
the `resilience.execution.duration` histogram in seconds. Without `WithTelemetry` nothing is
emitted.

```csharp
using ResulTus;
using ResulTus.Resilience;

var observedPolicy = new ResiliencePolicyBuilder()
    .WithTelemetry("orders")
    .Retry(maxAttempts: 3, baseDelay: TimeSpan.FromMilliseconds(50))
    .Build();

var observedOutcome = await observedPolicy.ExecuteAsync(async cancellationToken =>
{
    await Task.Yield();
    return Result<string>.Success("ok");
});
```

## Dependency injection

The optional `ResulTus.Resilience.DependencyInjection` package registers policies in
`Microsoft.Extensions.DependencyInjection`; it references the dependency-injection and
configuration/options abstractions needed by its options binding overloads, and no Polly.
`Microsoft.Extensions.Resilience` is not referenced because it pulls Polly.

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus.Resilience;
using ResulTus.Resilience.DependencyInjection;

var diServices = new ServiceCollection();
diServices.AddResiliencePolicy(builder => builder
    .Retry(maxAttempts: 3, baseDelay: TimeSpan.FromMilliseconds(50))
    .Timeout(TimeSpan.FromSeconds(2)));
diServices.AddResiliencePolicy("http", builder => builder
    .Retry(maxAttempts: 2, baseDelay: TimeSpan.FromMilliseconds(100))
    .CircuitBreaker(failureThreshold: 5, openDuration: TimeSpan.FromSeconds(30)));

using var diProvider = diServices.BuildServiceProvider();
var defaultPolicy = diProvider.GetRequiredService<ResiliencePolicy>();
var httpPolicy = diProvider.GetRequiredKeyedService<ResiliencePolicy>("http");
```

`AddResiliencePolicy(factory)` and `AddResiliencePolicy(name, factory)` accept a
`Func<IServiceProvider, ResiliencePolicy>` and build the singleton lazily on first resolution,
passing the resolving provider. `AddResiliencePolicy` also accepts `ResilienceOptions`,
`IOptions<ResilienceOptions>` and `IConfigurationSection` for the default and named policies; the
configuration-section overload is annotated with `RequiresUnreferencedCode`/`RequiresDynamicCode`
because configuration binding uses reflection and dynamic code. `AddResiliencePolicy<TRequest>(...)`
registers a keyed singleton under `typeof(TRequest)` so each request type owns its circuit breaker
and rate limiter instead of sharing one policy; resolve it with
`GetRequiredKeyedService<ResiliencePolicy>(typeof(TRequest))`. An earlier registration wins and a
suppressed factory never runs.

```csharp
public sealed record MediatorResilienceSettings(int MaxAttempts, TimeSpan BaseDelay);
```

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus.Resilience;
using ResulTus.Resilience.DependencyInjection;

var settingsServices = new ServiceCollection();
settingsServices.AddSingleton(new MediatorResilienceSettings(3, TimeSpan.FromMilliseconds(50)));
settingsServices.AddResiliencePolicy("mediator", provider =>
{
    var settings = provider.GetRequiredService<MediatorResilienceSettings>();
    return new ResiliencePolicyBuilder()
        .Retry(settings.MaxAttempts, settings.BaseDelay)
        .Build();
});

using var settingsProvider = settingsServices.BuildServiceProvider();
var mediatorPolicy = settingsProvider.GetRequiredKeyedService<ResiliencePolicy>("mediator");
```

## Cancellation, exceptions and time

- Caller cancellation propagates as `OperationCanceledException`; it is never converted to a
  failure, never retried, and cancellation during a retry delay or rate-limit queue propagates the
  same way. At the post-await result commitment check, caller cancellation takes precedence
  over a returned value, failure, classifier, breaker bookkeeping or retry callback. A cancellation
  after that commitment does not reverse the recorded outcome.
- Only per-attempt timeout-induced cancellation becomes `ResilienceErrors.Timeout()`; an opted-in total deadline has the distinct terminal `ResilienceErrors.DeadlineExceeded()`.
- Non-cancellation exceptions thrown by the operation propagate unchanged and are not retried.
- Exceptions thrown by a transient classifier also propagate unchanged. A half-open probe slot
  is released if classification throws, allowing a later call to probe again.
- When a timeout or caller cancellation abandons a timed operation or a hedged wait, the policy
  does not forcibly terminate non-cooperative work. It cancels the provided token and observes
  faults from abandoned tasks; operations must cooperate to prevent continued side effects.
  Operations are expected to return results rather than throw.
- `WithTimeProvider(TimeProvider)` replaces the clock used for retry delays, timeout/deadline timers,
  rate-limit windows and circuit-open windows (default `TimeProvider.System`); tests can drive time
  deterministically.
- The timer-backed retry base/cap, timeout, deadline, hedge delay, and rate-limit window when a waiting queue
  is enabled must not exceed 4,294,967,294 ms. Builder and options-based registration reject invalid
  durations eagerly. Timer scheduling has millisecond precision (queued rate-limit waits round a
  positive remainder upwards). Circuit-open and rate-limit windows use monotonic timestamps,
  independent of UTC corrections.
  Pure circuit-open and fail-fast rate-limit windows are not timer-backed and allow any positive `TimeSpan`.

## Limitations

- 1.0.0 covers retry, exponential backoff, per-attempt timeout, circuit breaker, hedging,
  fixed-window rate limiting, in-box telemetry and optional DI registration; concurrency limiting,
  bulkhead isolation and telemetry exporters are out of scope.
- Only errors matching the transient classifier are retried or counted by the breaker.
- No performance claim is made in 1.0.0; execution uses the async state machine plus the configured
  timers, rate limiter, circuit state and optional telemetry.
- A default or named policy is a singleton and shares its circuit breaker and rate limiter state;
  use the per-request registration when unrelated requests must not share it.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
