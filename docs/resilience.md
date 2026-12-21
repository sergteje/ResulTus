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

`ResulTus` — the result and error types. `TimeProvider` ships with .NET 8+. The package adds no
Polly or `Microsoft.Extensions.*` package reference.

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

The typed overload takes `policyErrorFactory` to map a policy error (timeout or open circuit) to
`TError`, and an optional `isRetryable` classifier. When `isRetryable` is `null`, typed failures are
neither retried nor counted by the circuit breaker.

## Cancellation, exceptions and time

- Caller cancellation propagates as `OperationCanceledException`; it is never converted to a
  failure, never retried, and cancellation during a retry delay propagates the same way.
- Only timeout-induced cancellation becomes `ResilienceErrors.Timeout()`.
- Non-cancellation exceptions thrown by the operation propagate unchanged and are not retried.
  Operations are expected to return results rather than throw.
- `WithTimeProvider(TimeProvider)` replaces the clock used for retry delays, timeout timers and
  circuit-open windows (default `TimeProvider.System`); tests can drive time deterministically.

## Limitations

- 0.1.0 covers retry, exponential backoff, per-attempt timeout and circuit breaker; hedging, rate
  limiting, bulkhead isolation and telemetry are out of scope.
- Only errors matching the transient classifier are retried or counted by the breaker.
- No performance claim is made in 0.1.0; execution uses the async state machine plus the configured
  timers and circuit state.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
