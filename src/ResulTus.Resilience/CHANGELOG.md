# ResulTus.Resilience changelog

All notable changes to `ResulTus.Resilience` are documented in this file.

## [Unreleased]

## [0.1.0] - 2026-12-21

### Added

- `ResiliencePolicyBuilder` and `ResiliencePolicy` with retry and exponential backoff, per-attempt
  timeout and a thread-safe circuit breaker (open, single half-open probe, reopen/close) over
  `Result`, `Result<T>` and `Result<TSuccess, TError>`.
- `ResilienceErrors` with `Timeout`/`CircuitOpen` codes and the default transient classifier.
- `ExecuteAsync` for `Task`-returning operations and `ExecuteValueTaskAsync` for `ValueTask`
  operations, with caller cancellation propagation and typed error mapping.
- `WithTimeProvider` for deterministic clocks.
