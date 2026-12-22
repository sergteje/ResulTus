# ResulTus.Workflow

**Objective.** Next roadmap phase (`ECOSYSTEM.md` §4.5): functional, in-process workflows over a
typed state. Sequential async/sync steps transform the state and short-circuit on `Result` failure;
steps may declare compensations that run in reverse order on failure; conditions and branches
choose sub-sequences; a terminal recovery handler can turn a failure (after compensations) into a
successful state. No distributed engine, no persistence, no scheduler, no Mediator dependency.
**Branch.** `feat/workflow`
**Delivery.** New package with independent SemVer (`0.1.0` initial, baseline empty until first
release), its own `CHANGELOG.md`, tests, API snapshot, docs and gates; push/PR and release stay
with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Workflow.Tests/ResulTus.Workflow.Tests.csproj -c Release`).

## Specs

**S1 - Package and dependencies.** `src/ResulTus.Workflow` multi-targets
`net8.0;net9.0;net10.0;net11.0`, has its own `README.md`, `CHANGELOG.md`, `<Version>0.1.0</Version>`
and an empty `<PackageValidationBaselineVersion>`, references only `ResulTus`, and has no generator
or extra dependency. AOT/trimming settings are inherited.

**S2 - Builder API.** `WorkflowBuilder<TState>` exposes `Then(Func<TState, Result<TState>>)` and
`Then(Func<TState, CancellationToken, Task<Result<TState>>>)`,
`ThenCompensated(Func<TState, Result<TState>>, Func<TState, Result>)`,
`ThenCompensated(Func<TState, CancellationToken, Task<Result<TState>>>,
Func<TState, CancellationToken, Task<Result>>)`,
`When(Func<TState, bool>, Action<WorkflowBranchBuilder<TState>>)`,
`Branch(Func<TState, bool>, Action<WorkflowBranchBuilder<TState>>,
Action<WorkflowBranchBuilder<TState>>)`, `Recover(Func<TState, Error, Result<TState>>)` and
`Recover(Func<TState, Error, CancellationToken, Task<Result<TState>>>)`, plus `Build()`.
`WorkflowBranchBuilder<TState>` exposes the same step/condition/branch methods without `Recover`.
All methods validate null arguments, are fluent, and `Build()` snapshots the configured nodes and
recovery so later builder changes do not affect built workflows. `WorkflowBuilder<TState>.Create()`
returns a new builder.

**S3 - Execution, compensations and recovery.** `Workflow<TState>.ExecuteAsync(TState initialState,
CancellationToken cancellationToken = default)` returns
`ValueTask<Result<TState, WorkflowError>>`. Nodes run in registration order and update the current
state on success; the first `Result` failure short-circuits the remaining nodes. On failure, the
compensations of every succeeded step that declared one run in reverse order with the last
successful state; every compensation is attempted and failed compensations are collected in
execution order. When no compensation failed and a recovery handler is configured, it runs with
that last state and the primary error: a successful recovery yields success with the recovered
state, a failed recovery yields failure carrying the recovery error. Without recovery, or when any
compensation failed, the result is failure carrying the primary step error and the compensation
errors. Exceptions (including `OperationCanceledException`) propagate unchanged and do not run
compensations. An empty workflow succeeds with the initial state. Each execution keeps its own
compensation list.

**S4 - Conditions and branching.** `When` runs its branch only when the predicate accepts the
current state; `Branch` chooses either the true or false branch. Predicates are evaluated on the
state at that point, branches may nest, and compensations declared inside an executed branch take
part in the same reverse-order rollback as outer steps; skipped branches are not evaluated.

**S5 - Errors.** `WorkflowError` is a sealed class carrying the final `Error` and the ordered
`CompensationErrors` list (copied, empty when none), with `HasCompensationErrors`; null
compensation input becomes an empty list. `Error` is the step failure (or recovery failure when a
recovery ran and failed).

**S6 - Verification and integration gates.** Tests cover every rule through public behavior:
empty workflow, sync and async steps, state propagation, short-circuit, reverse compensation order
with last state, compensation failures collecting all attempts, `When`/`Branch` and nesting,
recovery success/failure and skip on compensation errors, cancellation/exception propagation,
builder snapshotting, reuse/concurrent executions and argument validation. Solution entries for
runtime and `tests/ResulTus.Workflow.Tests`; API snapshot `ResulTus.Workflow.txt` through
`ApiSnapshot`/ApiCompat; coverage gate ≥90%; DocFX scope includes `ResulTus.Workflow` and
`DocfxSiteConfigTests` is updated; SnippetGate docs/README; root README EN/ES rows; AotSmoke
exercises a workflow with compensation and branching under trimming/Native AOT.

**S7 - Documentation.** `docs/workflow.md` guide (install, builder, steps, compensations, failure
and recovery, conditions/branching, errors, cancellation, limitations) with compiled fences;
package `README.md`/`CHANGELOG.md` `[0.1.0]`; root README EN/ES package and guide rows;
`ECOSYSTEM.md` status. Mediator integration is documented as a pattern (steps call the mediator
and return its `Result`), with no Mediator dependency in this package.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3, S4, S5 | inline | done | 7709e86 |
| T2 | S6 | inline | done | 663feef |
| T3 | S6, S7 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-22).** "adelante" — start the next roadmap phase,
`ResulTus.Workflow`, after the Resilience 0.1.0 releases; follow the ODD specification-first flow
used for Union, Contracts and Resilience.

**L2 - RED/GREEN and verification evidence (2026-12-22).** Test-first: the public API scaffold
compiled and the 38 new tests failed RED on net10.0 (37 failing; only `Create` passed); the
implementation made them GREEN 38/38 on net8/9/10/11. Release build 0 warnings/0 errors; full
solution tests green (exit 0); ApiCompat 18/18; `ResulTus.Workflow` coverage 100.00% lines
(388/388, gate >=90%); SnippetGate 39 documents/200 blocks; DocFX 0 warnings/0 errors;
`dotnet pack` produced `ResulTus.Workflow.0.1.0` nupkg/snupkg; AotSmoke trimmed publish and run
passed including branching, compensation, recovery and failure paths. Local Native AOT link
remains blocked by the host's missing `advapi32.lib`; CI covers it.
