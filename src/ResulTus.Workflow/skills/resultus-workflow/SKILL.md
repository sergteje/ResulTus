---
name: resultus-workflow
description: "Trigger: ResulTus.Workflow, WorkflowBuilder, ThenCompensated, RepeatWhile, Parallel, WorkflowError, compensation. Compose in-process Result workflows with recovery."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when composing sequential in-process steps over a typed state that return `Result`, adding compensations for completed steps, branching conditionally, explicitly composing bounded independent parallel branches or configuring terminal recovery.

## Hard Rules

- Workflows are built with `WorkflowBuilder<TState>.Create()`, append steps and finish with `.Build()`; a built workflow is immutable and each execution owns its compensation list.
- `ExecuteAsync(initialState)` returns `ValueTask<Result<TState, WorkflowError>>`; an empty workflow succeeds with the initial state.
- Steps short-circuit on the first failure; `Then` accepts synchronous or asynchronous `Result` steps.
- `ThenCompensated(step, compensation)` records a compensation that runs if a later step fails. On failure, compensations of succeeded steps run in reverse order with the last successful state.
- Returned compensation failures do not stop subsequent attempts; failures are collected in execution order in `WorkflowError.CompensationErrors`. An ordinary thrown compensation still propagates. `Recover(handler)` runs only when no compensation failed; recovery success makes the workflow succeed, recovery failure reports its error.
- Exceptions, including `OperationCanceledException`, propagate unchanged and do not run compensations by default. Opt into `CompensateOnExceptionalTermination(cleanupTimeout, reportFailure)` for best-effort reverse cleanup of completed steps on a forward exception or cancellation. The independent deadline is cooperative; the original exception is rethrown, recovery does not run, and the optional observer receives cleanup errors/exceptions. Compensations must be idempotent; no atomicity is guaranteed.
- `ThenWorkflow(workflow)` appends immutable same-state nodes to the shared compensation stack. A composed workflow must not have its own recovery or exceptional compensation policy; configure these only on the enclosing workflow.
- `When(condition, branch)` runs a branch only when the predicate accepts current state; `Branch(condition, onTrue, onFalse)` runs one of two branches.
- `RepeatWhile(condition, maxIterations, body)` executes a snapshotted body sequentially while the predicate accepts state, with a nonnegative mandatory bound. True at the bound returns `Workflow.IterationLimitExceeded`, false succeeds even at zero. Completed steps share the enclosing compensation stack; no implicit retry or parallelism.
- `Parallel(maxConcurrency, createBranchState, merge, branches)` is explicit opt-in: positive per-node bound, independent input factory, no shared mutable state or resources, merge once with successful outputs in registration order. Stop admission on observed failure/cancellation, drain started branches before unwind; no forced sibling interruption. Each branch compensates its completed steps with its own last successful state in reverse branch/step order. Caller cancellation wins, then lowest-index thrown exception, then lowest-index returned functional error; other returned branch errors are exposed in immutable `WorkflowError.SecondaryErrors`. Exceptional cleanup remains opt-in.
- Use `ExecuteObservedAsync(initialState, observer, cancellationToken)` for metadata-only operation observation. The observer sees stable structural paths, operation and phase; no state, error or exception payload. Callbacks run inline and are serialized within one execution; parallel events can interleave. Their exceptions are ignored. `ExecuteAsync` remains the non-observed route.
- Use `ExecuteWithActivityAsync` to add fixed-name, bounded metadata-only events to the existing ambient activity when it requests all data. No listener or exporter is installed; when there is no recorded ambient activity the normal path executes. Activity ownership stays with the caller; use only for bounded workflows.
- Workflow is not distributed: no persistence, scheduler or cross-process fan-out. Retry/timeout/circuit breaker stay in `ResulTus.Resilience`.

## Decision Gates

| Need | Builder method |
| --- | --- |
| Append sync/async step | `Then(step)` |
| Reuse a built same-state sequence | `ThenWorkflow(workflow)` |
| Undo step if later failure | `ThenCompensated(step, compensation)` |
| Optional conditional branch | `When(condition, branch)` |
| Exclusive branch | `Branch(condition, onTrue, onFalse)` |
| Bounded sequential iteration | `RepeatWhile(condition, maxIterations, body)` |
| Bounded independent fan-out | `Parallel(maxConcurrency, createBranchState, merge, branches)` |
| Terminal fallback | `Recover(handler)` (only when compensations succeeded) |
| Snapshot workflow | `Build()` |

## Execution Steps

1. Define the state type and create `WorkflowBuilder<TState>.Create()`.
2. Append steps in order; use `ThenCompensated` for side effects that need rollback.
3. Add conditional/branch nodes and a `Recover` handler only where the business rule requires it.
4. Call `Build()` once and reuse the immutable workflow.
5. `await workflow.ExecuteAsync(initialState)`, then inspect `WorkflowError.Error`, `SecondaryErrors` and `CompensationErrors`.

## Output Contract

Return workflow construction and execution code that states failure/compensation ordering, recovery eligibility, and cancellation/exception propagation.

## References

No additional local files; this skill is self-contained.
