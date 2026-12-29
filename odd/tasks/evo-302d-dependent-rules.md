# Explicit prerequisite and dependent validation rules (EVO-302d / #333)

Objective: named, earlier-rule dependencies in fluent Contracts, with stable order and isolated per-execution outcomes.
Branch: feat/evo-302d-dependent-rules. Delivery: independent #333 PR after exact hosted proof; no release or version change.
Test runner: existing Release xUnit v3/VSTest, all supported target frameworks; targeted existing Contracts benchmark if ordinary path changes.

## Specs

- S1 — "Reglas dependientes entre sí."
- S2 — Explicit ordinal identities and prerequisites; reject duplicates, missing/forward/cyclic references before the configured validator executes. Execute each prerequisite once in established order.
- S3 — Failed prerequisites suppress dependent callbacks and duplicate errors; selected dependent with skipped/excluded prerequisite returns typed unavailable issue without auto-inclusion. Preserve scope/cascade, context and cancellation.
- S4 — Existing APIs/behavior, independent concurrent executions, no reflection or mandatory dependencies; packed consumer and API snapshot, scoped comparison when ordinary path changes.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Decide identity namespace, ordering and unavailable semantics | S1,S2,S3 | Current #332 main + #333 | Implemented design | This document |
| T2: Add two preceding-rule modifiers and one-time preflight | S1,S2,S4 | Rule/collection builders + config | Pending verification | — |
| T3: Track per-execution outcomes and suppress dependent callbacks | S2,S3,S4 | Dependency-only cache + runner | Pending verification | — |
| T4: Regression, packed consumer, API snapshot and docs | S1,S2,S3,S4 | Existing quality surfaces | Pending verification | — |
| T5: Validate exact candidate and scoped ordinary-path performance | S1,S2,S3,S4 | Hosted proof; only affected existing FixedRule scenario | Pending | — |

## Log

- L1 — "Reglas dependientes entre sí."
- L2 — #332 is integrated on main 7b3048acac3a90260108a547832c44e4471a0539 with actual CI green. Existing validation configuration freezes under lock and each fluent child obtains its own condition cache. Use ordinal validator-local IDs across all rule sets; no cross-validator identity scope.
- L3 — `WithRuleId` names the preceding rule; `DependsOn` lists existing earlier-rule identities in actual chain/rule execution order. Multiple and repeated prerequisites are deduplicated. Forward/self/cyclic and unknown references fail preflight; duplicate IDs reject. No graph scheduler or expression inference.
- L4 — Per-execution dependency-only cache records named rule outcomes once; ordinary condition cache remains without dependency fields or dictionary. Actual failed/blocked prerequisite wins over skipped/unavailable ones and suppresses dependent callbacks/errors. Selected dependent with unevaluated prerequisite gets `Contract.DependencyUnavailable`, without implicitly evaluating excluded paths/RuleSets. Dependency check precedes own conditions; configured cascade and original cancellation/exception behavior apply.
- L5 — No performance claim until comparable measured evidence; restrict ordinary path comparison to existing Contracts FixedRule scenario and two baseline/candidate passes on one runner, without editing the separate #330 benchmark inventory. No new runtime or test package.
