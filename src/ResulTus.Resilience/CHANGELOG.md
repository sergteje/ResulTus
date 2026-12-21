# ResulTus.Resilience changelog

All notable changes to `ResulTus.Resilience` are documented in this file.

## [Unreleased]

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
