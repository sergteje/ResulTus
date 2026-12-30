# EVO-404 — Explicit bounded parallel Workflow branches (#348)

Objective: add explicitly independent bounded asynchronous fan-out/fan-in with deterministic compensation, retaining sequential behavior.
Branch: `feat/evo-404-bounded-parallel-workflow`
Delivery: one independent PR, no new dependencies or package publication.
Test runner: Release Workflow tests across net8–11, API snapshots, existing packed and genuine Native AOT/trimming fixtures, full CI.

## Specs

- S1 — "Sí, implementa Parallel #348"
- S2 — "Define opt-in node, bounded degree, immutable/copied branch input, branch-local state/compensation journals, explicit ordered merge invoked exactly once only after all branches succeed."
- S3 — "Establish deterministic structural branch/error ordering and primary/secondary failure policy, stop admission and observe/drain started work before compensation."
- S4 — "Compensation exactly once in defined reverse branch/step order; preserve prior exceptional cancellation policy and report compensation failures."
- S5 — "Clarify state ownership, noncooperative work and no rollback promise; observer paths deterministic without shared sensitive state."
- S6 — "Branch exception/external cancellation/compensation failure tested under explicit policy; reuse same plan concurrently and sequential behavior unchanged."
- S7 — "Owner-approved contract and packed/AOT fixture prior to any release."

## Tasks

| Task | Specs | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2,S3,S4,S5 | Freeze owner-approved API and failure semantics | Complete | This ODD |
| T2 | S2,S3,S4,S5 | Implement explicit parallel node and branch-local journals | Implemented; CI pending | This candidate |
| T3 | S2,S3,S4,S5,S6 | Deterministic public-interface tests, sequential regressions | Implemented; CI pending | This candidate |
| T4 | S5,S7 | Docs, API, packed and AOT witnesses | Implemented; CI pending | This candidate |
| T5 | S6,S7 | Full existing Release verification and evidence | Pending | — |

## Log

- L1 — "Sí, implementa Parallel #348"
- L2 — Issue #348 requires explicit owner approval; owner chose the above option after the design question: bounded concurrency, independent branch state, explicit registration-order merge only when all succeed, reverse deterministic compensation of completed steps on failure, sequential behavior unchanged. No Fody, dependency, release, version or tag changes.
- L3 — Exact baseline 2d8a53d59722f5942c0f91a204bcb32848885c44. Introduce the same `Parallel(int maxConcurrency, Func<TState,int,TState> createBranchState, Func<TState,IReadOnlyList<TState>,Result<TState>> merge, params Action<WorkflowBranchBuilder<TState>>[] branches)` method on root and branch builders. Explicit factory receives outer state and zero-based branch index; return independent snapshots or immutable states, never share mutable state, scopes or transactions. No Task.Run or forced cancellation; bound is per node and asynchronous overlap only. Nodes snapshot at configuration. Merge receives original state plus ordered branch results, exactly once if all succeed, returns a Result. Recovery sees pre-fan-out state when parallel node fails.
- L4 — Stop admitting new branches when a failure or cancellation is observed; drain started branches before committing their journals/compensating. Caller cancellation takes precedence, then lowest registration-index thrown exception (rethrow original using EDI), then lowest-index returned functional error. Distinct secondary functional errors (including duplicate values from distinct branches) remain in immutable `WorkflowError.SecondaryErrors` in structural registration order. Preserve existing constructor, Error and CompensationErrors. Recovery success is still success; failed recovery sets Error to its terminal error, retains secondary branch errors. No branch cancellation invented on ordinary Result failure.
- L5 — A successful step's compensation belongs to that branch's journal; bind to the branch's last successful state before appending journals in registration order. Nested bound compensations retain their own state. Existing outer compensation uses its own last successful state; reverse unwind order across all entries, including successful steps in failed branches. Returned-compensation failures are collected as before; thrown compensations on ordinary failure still propagate as before. Exceptional opt-in independent cooperative cleanup deadline and reporting remain unchanged; default exceptions/OCE do not compensate. No atomic rollback or interruption promise.
- L6 — Stable metadata-only paths `.../parallel/i/j` and additive enum value; serialize observation callbacks within one execution, maintain branch-local paths and registration-order journal assembly. Completion event interleaving is not deterministic. Reusing the immutable plan is isolated; caller-supplied callbacks and state factory must be safe to share across concurrent executions.

- L7 — Implemented the opt-in scheduler with one branch task per admitted branch; a task observes its own thrown exception and is drained by the scheduler. No new runtime dependency, no release/version changes. Added public-interface tests and packed/AOT witnesses. CI evidence pending; no performance or compatibility claim before measured runs.

- L8 — Independent review requested explicit witnesses for two thrown branches (lower registered branch faults last), unrelated branch-local cancellation token/identity and a merge exception that also cancels the caller. Added those tests without changing product code; clarified merge callback exception precedence and branch state references in the guides. The bounded wait used for the third-admission test is a watchdog, not a timing assertion.
