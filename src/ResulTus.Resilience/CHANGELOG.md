# ResulTus.Resilience changelog

All notable changes to `ResulTus.Resilience` are documented in this file.

## [Unreleased]

## [1.2.0] - 2026-12-30

### Added

- Opt-in `ResiliencePolicyBuilder.Deadline` and `ResilienceOptions.Deadline` cap the entire operation budget, including waits, retry and hedge stages, without changing per-attempt timeout. Terminal `Resilience.DeadlineExceeded` is distinct from attempt timeout; caller cancellation retains precedence (#350).

## [1.1.5] - 2026-12-25

### Fixed

- Classify all typed failure payloads, including permitted null values.
- Measure fixed-window rate-limit and circuit-recovery intervals with monotonic timestamps, independent of UTC corrections.

## [1.1.4] - 2026-12-25

### Fixed

- Keep timeout outcomes when cancellation callbacks throw or synchronous work returns late. Grow hedge storage on demand.

## [1.1.3] - 2026-12-25

### Fixed

- Preserve hedging's primary outcome and observe abandoned copies when internal cancellation
  callbacks throw, with an opt-in diagnostic event (#109).
- Validate timer-backed durations against the .NET timer limit; compare elapsed circuit and
  rate-limit windows without overflowing absolute date arithmetic (#110).
- Check caller cancellation before committing a returned attempt outcome, preserving the
  half-open probe lease and avoiding canceled-result retry or breaker bookkeeping (#111).

## [1.1.2] - 2026-12-25

### Fixed

- Prevent multiple queued rate-limit callers from repeatedly deferring one another. Grant permits
  in FIFO order and hand off to the next waiter on cancellation (#108).

## [1.1.1] - 2026-12-25

### Fixed

- Release a half-open circuit probe when a transient classifier throws (untyped and typed).
- Stop waiting on pending hedge copies when the caller cancels, even when copies ignore cancellation.
- Observe late faults of operations abandoned by per-attempt timeout or caller cancellation.

## [1.1.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-resilience/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.0.0] - 2026-12-23

### Added

- `RetryAttempt<TError>` and `ResiliencePolicyBuilder.OnRetry<TError>(Action<RetryAttempt<TError>>)`
  so typed `Result<TSuccess, TError>` executions receive the failed typed error.
- `ResilienceOptions` and `ResiliencePolicyBuilder.Configure(ResilienceOptions)` for options or
  configuration binding.
- Stable 1.0.0 release.

## [0.2.0] - 2026-12-23

### Added

- `OnRetry(Action<RetryAttempt>)` on `ResiliencePolicyBuilder` and the `RetryAttempt` readonly
  record struct, reporting the failed attempt, next attempt, maximum attempts, computed delay and
  the failed `Error` (null for typed executions without projecting `TError`) once per retry before
  the delay.

## [0.1.0] - 2026-12-21

### Added

- `ResiliencePolicyBuilder` and `ResiliencePolicy` with retry and exponential backoff, per-attempt
  timeout, a thread-safe circuit breaker (open, single half-open probe, reopen/close), hedging
  (staggered copies with winner cancellation) and fixed-window rate limiting with a bounded queue
  over `Result`, `Result<T>` and `Result<TSuccess, TError>`.
- `ResilienceErrors` with `Timeout`/`CircuitOpen`/`RateLimited` codes and the default transient
  classifier.
- `ExecuteAsync` for `Task`-returning operations and `ExecuteValueTaskAsync` for `ValueTask`
  operations, with caller cancellation propagation and typed error mapping.
- `WithTelemetry` opt-in `ActivitySource`/`Meter` instrumentation under `ResulTus.Resilience`.
- `WithTimeProvider` for deterministic clocks.
- Optional DI registration lives in `ResulTus.Resilience.DependencyInjection`.
