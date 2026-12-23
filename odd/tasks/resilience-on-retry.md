# ResulTus.Resilience OnRetry callback

**Objective.** Add an `OnRetry` hook to `ResulTus.Resilience` so a consumer such as Arquitectura's
`ResilienceBehavior` can observe each retry — the failed attempt, the configured maximum, the delay
before the next attempt and the failure — and log it without guessing attempt numbers or delays
itself. The hook is tier-agnostic: the typed tier reports the retry metadata without forcing a
`TError` to `Error` projection.
**Branch.** `feat/resilience-on-retry`
**Delivery.** Additive API on the existing `ResulTus.Resilience` package (independent SemVer;
release preparation keeps `<Version>`/baseline handling for the owner; the next independent
release is `0.2.0`). No new dependency or package; push/PR/merge/release stay with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Resilience.Tests/ResulTus.Resilience.Tests.csproj -c Release`).

## Specs

**S1 - Compatibility and package.** `ResulTus.Resilience` keeps targeting
`net8.0;net9.0;net10.0;net11.0` with trimming/AOT enabled and the same `ResulTus` reference. All
existing builder options, `ResiliencePolicy` execution overloads, retry behavior, delays, circuit
breaker, hedging, rate limiting and telemetry keep their signatures and behavior when `OnRetry` is
not configured. The new surface is additive and XML-documented.

**S2 - Retry observation.** `ResiliencePolicyBuilder.OnRetry(Action<RetryAttempt> onRetry)`
records the callback (calling it again replaces the previous one) and returns the builder;
`null` throws `ArgumentNullException` naming `onRetry`. `RetryAttempt` is a public
`readonly record struct` carrying `Attempt` (the 1-based number of the attempt that just failed),
`MaxAttempts` (the configured total attempts), `Delay` (the computed delay before the next
attempt), `Error` (the failed `Error` when one exists, otherwise `null`) and `NextAttempt`
(`Attempt + 1`). The callback runs once per retry, after a transient failure when another attempt
will run and before the configured delay (including when the delay is zero). It never runs on
success, on a non-transient failure, on the final attempt, for rate-limit or open-circuit
rejections, or when the operation throws or is canceled. Exceptions thrown by the callback
propagate unchanged and the delay is not awaited.

**S3 - Tier behavior.** Unit `Result` and `Result<T>` executions populate `Error` with the failed
`Error` they carried (including a policy-produced timeout). Typed `Result<TSuccess, TError>`
executions populate the attempt, maximum and delay, and leave `Error` `null`; the policy never
invokes `policyErrorFactory` or any projection just to fill the callback. The callback applies
equally to `ExecuteAsync` and `ExecuteValueTaskAsync` across all three tiers.

**S4 - Verification.** Tests cover every behavior through the public API with a deterministic
`TimeProvider`: one callback per retry with the exact attempt/max/delay/`NextAttempt`, untyped and
unit tiers carrying the failed error, typed tier leaving `Error` `null` without invoking
`policyErrorFactory`, success/non-transient/single-attempt cases not invoking the callback, a zero
delay still invoking it, the callback running before the delay timer is scheduled, callback
exceptions propagating without scheduling the delay, `null` callback validation, replacement by a
later `OnRetry` call, and both `Task` and `ValueTask` execution paths. The `ResulTus.Resilience`
module stays at or above the 90% coverage gate; Release build, full solution tests, ApiCompat
snapshot, SnippetGate and DocFX stay green.

**S5 - Documentation.** `src/ResulTus.Resilience/README.md` and `docs/resilience.md` document
`OnRetry` and `RetryAttempt` with a compiled snippet; `src/ResulTus.Resilience/CHANGELOG.md` and
the root `CHANGELOG.md` record the additive change under `[Unreleased]`.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3 | inline | done | 43f99d2 |
| T2 | S4 | inline | done | 43f99d2 |
| T3 | S4, S5 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-23).** "Venga siguiente pues" — continue the proposal order with
`ResulTus.Resilience` `OnRetry` for `ResilienceBehavior` in Arquitectura, so retries can be logged
with attempt, maximum, delay and the failed outcome without projecting `TError` to `Error`.

**L2 - RED/GREEN and verification evidence (2026-12-23).** Test-first: the new OnRetry tests were
written first and failed RED as missing-API compile errors (CS0246/CS1061); the implementation made
the focused suite GREEN 59/59 on net8/9/10/11. Release build 0 warnings/0 errors; full solution
tests green (exit 0); ApiCompat snapshot regenerated with the 15 new `ResulTus.Resilience` surface
lines; `ResulTus.Resilience` module coverage 97.36% lines (1034/1062, gate >=90%); SnippetGate 42
documents/235 blocks; DocFX 0 warnings/0 errors. Design: `RetryAttempt` is a readonly record struct
with `Attempt` (1-based failed attempt), `MaxAttempts`, `Delay`, `NextAttempt` and nullable `Error`
(populated for unit/`Result<T>`, null for typed executions so no projection or `policyErrorFactory`
call is forced); the callback runs after failure classification and before the delay so consumers
see the exact delay the policy will wait, and callback exceptions propagate without scheduling a
delay.

**L3 - Release preparation (2026-12-23).** Owner approved publishing the new package.
`ResulTus.Resilience` moves to `<Version>0.2.0</Version>` with the package changelog section
`[0.2.0] - 2026-12-23`; local `dotnet pack` produced the `0.2.0` nupkg/snupkg; release tag
`ResulTus.Resilience-v0.2.0`.
