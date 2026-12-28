# EVO-405b — Optional workflow observation

Objective: observe the operations of a sequential workflow without carrying application state (issue #287).
Branch: feat/evo-405b-workflow-observation. Delivery: draft feature PR; runner: GitHub Release CI (.NET 8–11, AOT).

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "A eso EF No nada relacionado con entity framework, lo odio"
- S4 — "Hay que hacer todas las issues y PRs"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Add explicit per-execution observer and structural identifiers | S1,S3,S4 | implementation | Implemented; prior full CI passed; renewed CI pending | — |
| T2: Preserve forward, reverse cleanup, recovery and cancellation semantics | S1,S4 | implementation and regression tests | Implemented; prior full CI passed; renewed CI pending | — |
| T3: Public API, package documentation, packed consumer and AOT sample | S1,S3,S4 | tests/docs | Implemented; prior snapshot and full CI passed; renewed CI pending | — |
| T4: Verify Release CI and applicable Arquitectura scenario | S2,S4 | CI and consumer | Prior CI passed; renewed CI and post-release consumer pending | — |

## Log

- L1: "Hay que hacer todas las issues y PRs"
- L2: Issue #287. Explicit per-call ExecuteObservedAsync(initialState, Action<WorkflowObservation>, cancellationToken) avoids changing existing ExecuteAsync or putting callbacks on reusable builders. Every started operation has exactly one terminal event (success, Result failure, cancellation, or fault). Workflow start occurs even for a pre-canceled token; skipped operations never start. Forward events are nested and ordered; branch paths use positional indexes and true/false segments; composed sequences are flattened so duplicate occurrences remain distinct. Compensation events reuse the completed step path with a distinct operation, in reverse order, for ordinary and exceptional cleanup; recovery has its own path. Observations contain only structure, operation and phase; no state, error, exception, timestamp, or request data.
- L3: Synchronous callbacks execute inline and should be non-blocking; observer exceptions are ignored, including observer-only OperationCanceledException, to preserve workflow termination. Callbacks are serialized within an execution but concurrent executions may call the same callback concurrently. Caller/workflow cancellation and exceptions remain unchanged. The disabled execution does not allocate path strings, event collections or observation context. No timing/allocation claim without measurement.
- L4: Arquitectura docs/lab-request-workflow.md describes an authorized command validation, private snapshot, conditional separation and terminal SQL unit of work. Metadata-only observation fits preflight/terminal stage visibility without exposing private state, tenant IDs, SQL data, notes or inventing compensation after commit. Verify a fictional consumer scenario after package publication. #294 correlation is a separate follow-up.

- L5: Added execution-local context, path generation only on opt-in, metadata-only operation events, and callback fault isolation. Tests cover sync/async, branches, reusable subworkflows, compensation and recovery, exceptions and cancellation, observer faults, concurrent and disabled execution. Packed and AOT samples execute the observer path. No local SDK; CI and the generated API snapshot are pending.

- L6: Isolated verification workflow [52165541919](https://github.com/sergteje/ResulTus/actions/runs/52165541919) generated the public snapshot using repository ApiSnapshot --write and executed ten focused tests on net10.0 successfully. Copied the generated lines without alteration. Added two further regression cases after that run; full feature-branch CI remains pending. No timing claim or Arquitectura verification yet.

- L7: Prior full branch CI [52165739211](https://github.com/sergteje/ResulTus/actions/runs/52165739211) passed all 12 jobs, including packed consumers, compiler consumers, Native AOT and documentation; dependency review [52165739234](https://github.com/sergteje/ResulTus/actions/runs/52165739234) passed. All 19 reported checks succeeded, including CodeQL and GitGuardian. Workflow tests: 67/67 passed on each of .NET 8, 9, 10 and 11. Forward synchronization with current main preserves the approved observation implementation, with renewed combined CI required. Consumer verification remains post-release; no local SDK or absolute allocation/timing claim.
