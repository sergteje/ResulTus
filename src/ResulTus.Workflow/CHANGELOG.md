# ResulTus.Workflow changelog

All notable changes to `ResulTus.Workflow` are documented in this file.

## [Unreleased]

## [0.6.0] - 2026-12-30

### Added

- Explicit bounded parallel fan-out/fan-in with independent branch state, ordered merge, deterministic reverse compensation and secondary returned failures.
- Explicit bounded sequential `RepeatWhile` on workflow and branch builders, with functional limit failure, shared compensation semantics and stable iteration observation paths.

## [0.5.0] - 2026-12-28

### Added

- Opt-in metadata-only observation with execution-local callbacks and stable structural step/branch paths, including compensation and recovery events.
- Opt-in correlation of metadata-only operation events with an existing recorded ambient Activity; bounded event tags and no new dependency or exporter.

## [0.4.0] - 2026-12-26

### Added

- Compose reusable same-state workflows with `ThenWorkflow`; appended nodes share the enclosing execution and compensation stack. Explicitly reject inner terminal recovery or exceptional-compensation policies.

## [0.3.1] - 2026-12-25

### Fixed

- Contain throwing cancellation callbacks from the exceptional compensation deadline timer; report callback failures without replacing the original termination.

## [0.3.0] - 2026-12-25

### Added

- Opt-in `CompensateOnExceptionalTermination` with an independent cooperative cleanup deadline, reverse-order compensation across nested branches, failure observation, and original exception/cancellation preservation. Default behavior is unchanged.

## [0.2.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-workflow/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [0.1.0] - 2026-12-22

### Added

- `WorkflowBuilder<TState>` with `Then`, `ThenCompensated`, `When`, `Branch`, `Recover` and
  `Build`, snapshotting nodes and recovery on build.
- `WorkflowBranchBuilder<TState>` offering the same step, condition and branching methods without
  `Recover`.
- `Workflow<TState>.ExecuteAsync` returning `ValueTask<Result<TState, WorkflowError>>` with
  sequential state propagation, failure short-circuit, reverse-order compensations receiving the
  last successful state, collection of every failed compensation in execution order, terminal
  recovery when no compensation failed, cancellation propagation and per-execution compensation
  state.
- `WorkflowError` carrying the final `Error`, the ordered `CompensationErrors` list and
  `HasCompensationErrors`.
