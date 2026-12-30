---
name: resultus-resilience
description: "Trigger: ResulTus.Resilience, ResiliencePolicyBuilder, retry, timeout, deadline, circuit breaker, hedge, rate limit, OnRetry. Add resilience to Result operations."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when an operation returning `Result`/`Result<T>`/`Result<TSuccess, TError>` needs retry with backoff, per-attempt timeout, optional total deadline, circuit breaker, hedging, rate limiting, retry observation or in-box telemetry.

## Hard Rules

- Build policies explicitly with `new ResiliencePolicyBuilder()` and `Build()`; policies are dependency-free and require no Polly or external resilience package.
- `Retry(maxAttempts, baseDelay, backoffFactor, maxDelay)` counts total attempts and applies exponential delay `min(maxDelay, baseDelay * factor^(n-1))`, with no delay after the last attempt.
- Each `Timeout(timeout)` applies per attempt (fresh timeout on retry); a policy timeout becomes `ResilienceErrors.Timeout()` with code `Resilience.Timeout`.
- Opt into a whole-operation monotonic budget with `Deadline(deadline)` / `ResilienceOptions.Deadline`; it includes rate-limit waits, retries and hedging. Expiration is terminal `ResilienceErrors.DeadlineExceeded()` (code `Resilience.DeadlineExceeded`), not another retry or a reinterpretation of `Timeout`. Caller cancellation wins when visible. Abandoning an asynchronous wait does not stop synchronous work or guarantee rollback: use only for safe cooperative/idempotent operations.
- `CircuitBreaker(failureThreshold, openDuration)` fails fast with `ResilienceErrors.CircuitOpen()` (`Resilience.CircuitOpen`), allows one half-open probe, and closes on success or non-transient result.
- Default transient classifier `ResilienceErrors.IsTransient` treats `Timeout` and `Unexpected` as transient; customize with `WithTransientClassifier(Func<Error,bool>)`.
- `OnRetry(Action<RetryAttempt>)` runs once per retry after a transient failure before delay; `OnRetry<TError>(Action<RetryAttempt<TError>>)` observes typed failures. It never runs on success, non-transient failure, final attempt, rate-limit/circuit rejection, cancellation or exceptions.
- Typed executions pass `errorSelector` and optional `isRetryable`; when `isRetryable` is null typed failures are never retried or counted by the breaker, and policy errors map through `policyErrorFactory`.
- Caller cancellation observed before result commitment propagates as `OperationCanceledException` and is never retried or counted against the breaker; operation exceptions propagate unchanged; only policy timeouts and opted-in total deadlines become results.
- `Hedge(maxHedgedAttempts, hedgeDelay)` races staggered copies and returns the first success, cancelling the rest. Throwing registrations during internal cleanup cannot replace the selected outcome; abandoned faults are observed. `RateLimit(permitLimit, window, queueLimit = 0)` fails fast with `ResilienceErrors.RateLimited()` (`Resilience.RateLimited`) when the queue is full.
- Timer-backed retry cap/base, timeout, deadline, hedge delay and queued rate-limit windows are bounded by 4,294,967,294 ms; validate options before execution. Elapsed circuit and fail-fast windows allow any positive `TimeSpan`.
- Recovery/fallback belongs to `ResulTus.Extensions.Recover`; do not duplicate it here.

## Decision Gates

| Need | Builder method / API |
| --- | --- |
| Retry transient failures | `Retry(...)` |
| Per-attempt timeout | `Timeout(...)` |
| Total operation deadline (opt-in) | `Deadline(...)` |
| Stop calling failing dependency | `CircuitBreaker(...)` |
| Slow-tail mitigation | `Hedge(...)` |
| Fixed-window throttling | `RateLimit(...)` |
| Observe retries | `OnRetry(...)` or `OnRetry<TError>(...)` |
| Metrics/Activity | `WithTelemetry(policyName)` |
| Deterministic tests | `WithTimeProvider(...)` |
| Load from options | `Configure(ResilienceOptions)` |

## Execution Steps

1. Choose the policy combination and build it once outside the request path.
2. Execute with `ExecuteAsync` for `Task`-returning operations or `ExecuteValueTaskAsync` for `ValueTask`; pass the caller's token.
3. For typed results supply `errorSelector`, `isRetryable` and `policyErrorFactory` as needed.
4. Observe retries with `OnRetry` and avoid logging secrets in callbacks.
5. Configure telemetry/clock only when needed; keep DI registration in the DI package.

## Output Contract

Return policy construction and execution code that preserves cancellation/exceptions and states which outcomes are retried, timed out or short-circuited.

## References

No additional local files; this skill is self-contained.
