# ResulTus.Resilience

**Objective.** Third roadmap phase (`ECOSYSTEM.md` §4.4), justified by the owner's named repeated
use: replacing Polly and similar third-party dependencies in the owner's own projects. A
dependency-free `ResulTus.Resilience` package with explicit policies over `Result` outcomes:
retry with exponential backoff, per-attempt timeout, circuit breaker, transient error
classification, `ValueTask` execution and cancellation propagation. No Polly reference and no
recovery layer (core `Recover` already covers fallback).
**Branch.** `feat/resilience`
**Delivery.** New package with independent SemVer (`0.1.0` initial, baseline empty until first
release), its own `CHANGELOG.md`, tests, API snapshot, docs and gates; push/PR and release stay
with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Resilience.Tests/ResulTus.Resilience.Tests.csproj -c Release`).

## Specs

**S1 - Package and dependencies.** `src/ResulTus.Resilience` multi-targets
`net8.0;net9.0;net10.0;net11.0`, has its own `README.md`, `CHANGELOG.md`, `<Version>0.1.0</Version>`
and an empty `<PackageValidationBaselineVersion>`, references only `ResulTus`, adds no Polly or
other package dependency, and targets AOT/trimming (`IsAotCompatible`/`IsTrimmable` inherited).

**S2 - Errors and classification.** `ResilienceErrors` exposes `TimeoutCode = "Resilience.Timeout"`,
`CircuitOpenCode = "Resilience.CircuitOpen"`, `Timeout()` returning a `ErrorType.Timeout` error,
`CircuitOpen()` returning a `ErrorType.Failure` error, and `IsTransient(Error)` classifying
`ErrorType.Timeout` and `ErrorType.Unexpected` as transient. The policy accepts an explicit
transient classifier (default `ResilienceErrors.IsTransient`); non-transient failures are never
retried and do not count against the circuit breaker.

**S3 - Retry and exponential backoff.** `ResiliencePolicyBuilder.Retry(maxAttempts, baseDelay,
backoffFactor, maxDelay)` configures total attempts (`>= 1`), non-negative base delay, factor
`>= 1`, and a maximum delay (`>= baseDelay`, default 30 s). After attempt `n` fails transiently and
attempts remain, the policy waits `min(maxDelay, baseDelay * backoffFactor^(n - 1))` through
`TimeProvider` and retries; there is no delay after the final attempt and no retry when the failure
is non-transient or `maxAttempts` is `1`. Invalid options fail fast at configuration time.

**S4 - Per-attempt timeout.** `ResiliencePolicyBuilder.Timeout(timeout)` with `timeout > 0` bounds
each attempt. The operation receives a linked token canceled by the caller token or the per-attempt
timeout timer created from `TimeProvider`; a timeout that cancels the attempt returns
`ResilienceErrors.Timeout()` as the attempt failure (which the retry/classifier may retry), while
caller cancellation propagates as `OperationCanceledException`.

**S5 - Circuit breaker.** `ResiliencePolicyBuilder.CircuitBreaker(failureThreshold,
openDuration)` with `failureThreshold >= 1` and `openDuration > 0`. Consecutive transient failures
open the circuit; while open, executions fail fast with `ResilienceErrors.CircuitOpen()` without
invoking the operation until `openDuration` elapses (measured through `TimeProvider`). The first
call after the open window is a single half-open probe; success (or a non-transient failure result)
closes the circuit and resets the failure count, a transient failure reopens it for another
`openDuration`, and concurrent callers during the probe fail fast. State transitions are
thread-safe and stale completions from a previous generation do not affect the current state.
Cancellation during a probe releases the probe slot without closing or counting it.

**S6 - Cancellation and exceptions.** Caller cancellation is control flow: `OperationCanceledException`
from the caller token propagates unchanged and is never converted to a `Result` failure or retried;
cancellation during retry delays propagates the same way. Non-cancellation exceptions from the
operation propagate unchanged and are not retried. Only timeout-induced cancellation is converted
to `ResilienceErrors.Timeout()`.

**S7 - Execution surface and typed results.** `ResiliencePolicy.ExecuteAsync` supports
`Func<CancellationToken, ValueTask<Result<T>>>`, `Func<CancellationToken, ValueTask<Result>>` and
`Func<CancellationToken, ValueTask<Result<TSuccess, TError>>>`. The typed overload accepts
`Func<Error, TError> policyErrorFactory` for timeout/circuit-open errors and an optional
`Func<TError, bool> isRetryable`; when it is `null`, failures are never retried and never count
against the circuit breaker. Policies are built once from `ResiliencePolicyBuilder` (immutable
configuration plus thread-safe breaker state), share no global state, and expose
`WithTimeProvider(TimeProvider)` for deterministic clocks (default `TimeProvider.System`).

**S8 - Verification.** Unit tests drive real policy behaviour through public APIs: retry count and
backoff schedule recorded via a fake `TimeProvider`, no retry on non-transient failures or after the
last attempt, timeout per attempt and retry of timeouts, caller cancellation propagation, circuit
open/fail-fast/half-open/reopen/close, concurrent probe exclusion, stale completion handling, typed
result error mapping and validation errors for invalid builder options. Full Release build/tests,
ApiCompat, coverage ≥90%, SnippetGate, DocFX, pack and trimmed AotSmoke stay green.

**S9 - Documentation and integration gates.** Solution entries for runtime and tests
(`tests/ResulTus.Resilience.Tests`); API snapshot `ResulTus.Resilience.txt` through
`ApiSnapshot`/ApiCompat; coverage gate entry; DocFX scope includes `ResulTus.Resilience` and
`DocfxSiteConfigTests` is updated; `docs/resilience.md` guide with compiled fences; package
`README.md`/`CHANGELOG.md` `[0.1.0]`; root README EN/ES rows; `ECOSYSTEM.md` status; AotSmoke
exercises a policy under trimming/Native AOT.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3, S4, S5, S6, S7 | inline | pending | |
| T2 | S8 | inline | pending | |
| T3 | S9 | inline | pending | |

## Log

**L1 - Owner request (2026-12-21).** "Adelante y si hacemos resilience"; when asked for the real
repeated use required by AGENTS.md: "Lo quiero para no depender de polly etc en proyectos míos
propios". Scope: dependency-free retry/backoff, timeout, circuit breaker and error classification
over Result outcomes; no Polly reference or adapter; no recovery layer (core `Recover` covers it).
