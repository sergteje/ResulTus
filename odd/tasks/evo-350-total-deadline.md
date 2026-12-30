# EVO-502a — Opt-in total resilience deadline

Objective: add a whole-operation budget for safe, explicitly opted-in calls without reinterpreting `Timeout`.
Issue: #350.
Branch: feat/evo-350-total-deadline
Baseline: 2d8a53d59722f5942c0f91a204bcb32848885c44 (owner approval after review of live consumer source).
No package release or dependency addition. Independent from DI quality issue #353.

## Specs

- S1 — Owner: "Sí, implementa Deadline #350". Use an operation-wide budget covering admission, backoff/retry, hedging and execution, independent of the existing timeout; keep caller cancellation exceptional and prefer safe cooperative/idempotent cases.
- S2 — #350: monotonic TimeProvider budget; no new physical attempt at or past expiration; typed Result error mapping, distinct from local attempt timeout, no classifier or retry of terminal deadline.
- S3 — #350: preserve old defaults, observe non-cooperative async tasks and release half-open probes/waiters; cancellation is not a guarantee of work termination. No automatic application to writes.
- S4 — #350: deterministic clock tests across admission, backoff, hedging, result boundaries, typed/null error, timer disposal, caller precedence and compatibility; packed/AOT proof; measure opt-in overhead before claiming performance.

## Tasks

| Task | Spec | Status |
| --- | --- | --- |
| Freeze additive API and terminal error | S1–S3 | Candidate |
| Reuse existing shared/typed loops and timing helpers | S1–S3 | Candidate |
| Deterministic fake-clock tests and legacy tests | S2–S4 | Candidate; CI pending |
| Packed consumer and NativeAOT sample | S4 | Candidate; CI pending |
| Benchmark fixture, API snapshot, docs and skill | S4 | Candidate; measurement pending |

## Decision log

- D1: `Deadline(TimeSpan)` and nullable `ResilienceOptions.Deadline`, independently validated in the existing positive platform timer range. `ResilienceErrors.DeadlineExceeded()` / `DeadlineExceededCode` is ErrorType.Timeout but terminal to the current execution.
- D2: Global linked token and timer surround the established loop; monotonic checks before admission/copies and results/classification and capped waits protect against scheduling delay. A local timeout before the overall boundary is unchanged. Caller cancellation observed before commitment wins. A classifier, callback or synchronous operation already running cannot be forcibly interrupted.
- D3: The deadline is a bound on a cancellable/asynchronous wait, not a physical lease or proof of side-effect rollback. Non-cooperative tasks are observed; no automatic use for writes, and no new concurrency policy. Half-open probe release and rate-limit cancellation reuse existing cleanup.
- D4: Existing Arquitectura master `46268c88` has 2min document/PDF deadlines, 5min export deadline, and 3s optional notification wake, all with separate side-effect/recovery expectations. Two production Weather reads already opt in to mediator retry (3 attempts, 400ms base, factor two); those are appropriate candidates only if their eventual end-to-end SLA is chosen. The user's SQL command timeout of 15s is not automatically a request budget. No modifications to Arquitectura.
- D5: NativeAOT/packed smoke uses a deterministic monotonic late result (not a hosted load test). Benchmark same synchronous operation without versus with opt-in deadline, existing BenchmarkDotNet project only. No overhead claim until measured. Read-only attached environment has no dotnet; full existing CI and exact-head review required, no workflow or gate changes.

- D6: Independent V1 source review identified fractional capped waits (Task.Delay truncates milliseconds). V2 preserves the exact planned remainder for retry observers and rounds only deadline-capped positive timer waits upward to timer precision; exact monotonic admission remains authoritative and linked cancellation still bounds the wait. Deterministic retry/hedge cases use 1.5 ms remaining and assert no new attempt after a 1 ms advance. Ordinary default delay and per-attempt timeout remain unchanged.

- D7: Exact V2 proof run 52706733119, jobs 163118857318 and 163118857663, stopped in build before any tests or packed consumers. Logs identify 19 xUnit1051 cancellation-token omission sites in the new test file on each supported TFM; no other distinct compiler error. Both AOT jobs and docs completed successfully, compiler consumer gate skipped its failed dependency. V3 passes the test context token at those 19 call sites without changing assertions, explicit caller-owned cancellation cases, production code or analyzer configuration. V3 proof remains required.

- D8: Exact V3 ordinary proof 52708048304 completed 12/12 jobs, 9,581 ordinary tests across 84 assembly/TFM summaries (138 Resilience each TFM), 780/799 unique Resilience lines = 97.62%, packed 25/25, both AOT jobs, docs and seven compiler jobs. The benchmark fixture remains unmeasured. Combined candidate overlays actual #389 main 4aee32b38500d5e8a0e0dd231bbf99ed17e2e76f: retain the entire latest AOT smoke including named DI scenarios; add only the deadline-specific smoke block/type. The #353 normalized exception switch maps the new builder parameter "deadline" to the compile-time nameof(ResilienceOptions.Deadline) field (no runtime property access); extend existing exhaustive and mixed invalid batch tests to verify atomicity and field order on combined source. Preserve existing minimum dependency, isolated old-public DI consumer fixture and all unrelated gates. Combined ordinary CI and independent review remain required.

- D9: V5 benchmark-fixture workflow 52712065119 (job 163136521058) compiled the new benchmark but did not call its validation: the existing CLI dispatcher explicitly lists both fixture validation and benchmark runner classes. V6 therefore adds the existing Deadline fixture's `Validate()` to `--verify-wave4-fixtures` and registers its class with the existing BenchmarkDotNet runner. No actual performance run, measurement, package, workflow or runtime changes. Exact V6 fixture and normal CI verification required.
