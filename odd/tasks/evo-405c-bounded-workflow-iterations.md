# EVO-405c — explicit bounded sequential workflow iterations

Objective: Add explicitly bounded sequential RepeatWhile that composes existing workflow nodes and compensation semantics.
Branch: feat/evo-405c-bounded-workflow-iterations
Delivery: Independent linked PR for #347; package publication separately authorized.
Test runner: dotnet test ResulTus.slnx -c Release; exact hosted reusable CI and focused controlled Q05 benchmark.

## Specs

- S1 — Owner: “Iteraciones controladas.”
- S2 — Owner: “Sí, implementa RepeatWhile”. Approved the bounded predicate contract and functional limit failure.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | Additive builders, node, observation paths and deterministic tests | Pending | — |
| T2 | S1,S2 | API snapshot, docs, existing packed and Native AOT consumer | Pending | — |
| T3 | S1,S2 | Q05 equivalent success measurement; complete reusable CI | Pending | — |

## Log

- L1: “Iteraciones controladas.”
- L2: Owner approved: “Sí, implementa RepeatWhile”; root confirmed the exact picker and follow-up. Issue #347, base f4fc3c23f14a9cd765e96e1fb27c0515e7d3b836. One explicit RepeatWhile(condition, maxIterations, body) on both workflow and branch builders; synchronous predicate and mandatory nonnegative maximum. Evaluate predicate before each iteration and after the last admitted body. Initially false succeeds with no body; true at zero or exhausted bound returns stable functional Error.Failure code Workflow.IterationLimitExceeded. Check caller token on both sides of predicate and after awaited body; propagate genuine exceptions and caller OCE using existing policy. Body configured once and snapshotted. Execute existing nodes with same compensation stack and progress; reverse exactly once under existing functional/exceptional policy, with existing last successful state semantics. Append observation Loop after existing enum members; child paths use zero-based iteration index and existing node positions, no state values or per-iteration mutable plan state. No async predicates, retry, parallelism, new dependency, version or release.
