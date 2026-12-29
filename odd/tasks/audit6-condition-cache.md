# Isolate property-dependent validation conditions (#317)

Objective: resolve audit F06-01 without changing public APIs or model-condition lazy evaluation. Branch: `audit6/contracts-validation-boundaries`. Delivery: reviewed PR and Release CI before considering package publication. Test runner: `dotnet test tests/ResulTus.Contracts.Tests/ResulTus.Contracts.Tests.csproj -c Release`.

## Specs

- S1 — "Pues venga ha crear las issues y los subagentes a resolver las issues"
- S2 — "Sin tocar arquitectura ya lo haré yo o dot"
- S3 — CV-42 and CV-45: a model-only predicate is evaluated lazily once per validation call; a reused value predicate is evaluated lazily once per property chain and per validation call, never with another chain's cached outcome. Nested validator and collection entries have independent invocation scopes. Preserve reference-identity caching, exception propagation and validation ordering.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Add public regression tests for reused property predicate in both orders, including lazy reuse within a chain and collections | S1,S3 | Contracts tests | Implemented; runtime execution pending CI | Pending |
| T2: Scope property-dependent predicate memoization to the chain invocation | S1,S3 | Contracts runtime | Implemented | Pending |
| T3: Execute focused tests and Release CI; record patch changelog under coordinated integration | S1,S2,S3 | Orchestrator | Pending | Pending |

## Log

- L1: "Pues venga ha crear las issues y los subagentes a resolver las issues"
- L2: Issue #317 opened on main `45515f0`. The current cache keys both predicate shapes by delegate reference alone. For a common `Func<Model, int, bool>` checking a property's value, the false from one property can incorrectly skip another property with a positive value. A chain snapshots its getter's value once, so a separate lazy reference-identity dictionary scoped to that chain invocation is sufficient and avoids comparing values or reported field names. Keep the validator-wide cache for model-only predicates. No state is stored on the configured validator and no external consumer is changed.

- L3: Public regression tests cover both property orders and sync/async entry points (including an actual async child rule), an identical reported path for both chains, once-per-chain reuse, preservation of validator-wide model caching, lazy skip behavior and per-collection-element isolation. The focused Release test command was attempted locally but exited 127 (dotnet not installed). git diff --check passed; compile and runtime verification remain pending CI.
