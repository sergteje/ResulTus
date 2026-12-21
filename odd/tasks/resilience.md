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
`>= 1`, and a maximum delay (`>= baseDelay`, default 30 s or `baseDelay` when that is larger).
After attempt `n` fails transiently and attempts remain, the policy waits
`min(maxDelay, baseDelay * backoffFactor^(n - 1))` through `TimeProvider` and retries; there is no
delay after the final attempt and no retry when the failure is non-transient or `maxAttempts` is
`1`. Invalid options fail fast at configuration time.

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

**S7 - Execution surface and typed results.** `ResiliencePolicy.ExecuteAsync` accepts
`Func<CancellationToken, Task<Result<T>>>`, `Func<CancellationToken, Task<Result>>` and
`Func<CancellationToken, Task<Result<TSuccess, TError>>>`; `ExecuteValueTaskAsync` offers the same
three shapes over `ValueTask` delegates. The typed overloads accept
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
| T1 | S1, S2, S3, S4, S5, S6, S7 | inline | done | 81edb80 |
| T2 | S8 | inline | done | 81edb80 |
| T3 | S9 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-21).** "Adelante y si hacemos resilience"; when asked for the real
repeated use required by AGENTS.md: "Lo quiero para no depender de polly etc en proyectos míos
propios". Scope: dependency-free retry/backoff, timeout, circuit breaker and error classification
over Result outcomes; no Polly reference or adapter; no recovery layer (core `Recover` covers it).

**L2 - Owner clarification and decision (2026-12-21).** "El paquete de Microsoft de resilience si
hace falta podemos usarlo, basicamente me quiero quitar todo el boilerplate además de tener
librería propia para mis proyectos". Decision: keep the in-house dependency-free engine because
`Microsoft.Extensions.Resilience` pulls Polly (`Polly.Core`/`Polly.Extensions`) and several
`Microsoft.Extensions.*` packages, reintroducing the dependency chain the owner wanted to avoid;
the Result-first API removes the per-project boilerplate. Optional Microsoft/Polly adapters stay a
follow-up only if hedging, rate limiting, telemetry or DI pipelines are needed later.

**L3 - Verification evidence (2026-12-21).** Release build 0 warnings/0 errors; full solution tests
green with `ResulTus.Resilience.Tests` 31/31 on net8/9/10/11 (deterministic `TestTimeProvider`,
backoff schedule, timeout enforcement, cancellation, circuit breaker state machine and concurrency,
typed results); ApiCompat 16/16; `ResulTus.Resilience` coverage 98.43% lines (500/508, gate >=90%);
SnippetGate 36 docs/186 blocks; DocFX 0 warnings/0 errors; `dotnet pack` produced
`ResulTus.Resilience.0.1.0` nupkg/snupkg; AotSmoke trimmed publish and run passed including a retry
policy. Local Native AOT link remains blocked by the host's missing `advapi32.lib`; CI covers it.
