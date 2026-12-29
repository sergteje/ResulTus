# Nested property path selection (EVO-302c / #332)

Objective: opt-in, reflection-free partial fluent validation for explicitly selected nested and collection fields.
Branch: feat/evo-302c-nested-selection. Delivery: independent #332 PR after executable proof, no release or version changes.
Test runner: existing Release xUnit v3/VSTest, all supported target frameworks; unchanged CI gates.

## Specs

- S1 — "Validación parcial de propiedades anidadas."
- S2 — Select canonical member paths and collection indexes/wildcards per execution. Parent paths include the subtree; a leaf selects only its fluent path. No excluded sibling work.
- S3 — Preserve full validation, rule order, existing rule sets, caller context, culture and cancellation. Do not extend existing validator interfaces.
- S4 — Malformed/empty and unresolved paths fail using typed selection issues; generated and arbitrary interface children remain whole-only. No reflection or dependencies.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Decide canonical paths and result semantics | S1,S2,S4 | Current main + #332 | Implemented design | This document |
| T2: Add fluent selection entry points and traversal | S1,S2,S3,S4 | Scope-local selection, rule and child builders | Pending verification | — |
| T3: Add direct regression and packed consumer cases | S2,S3,S4 | Existing test projects and consumer | Pending verification | — |
| T4: Update API snapshot, docs and skill | S1,S3,S4 | Existing Contracts surfaces | Pending verification | — |
| T5: Validate exact candidate with existing CI | S1,S2,S3,S4 | Hosted proof and ordinary PR | Pending | — |

## Log

- L1 — "Validación parcial de propiedades anidadas."
- L2 — #332 permits an additive fluent API only; no generated/opaque validator interface changes, EF, reflection or new dependencies. Inspect current ContractValidator, ContractRuleBuilder, ContractCollectionRuleBuilder, ContractConditionCache and prior audit #320 before changing traversal.
- L3 — Choose ordinal canonical member/index paths with [*] for element wildcard, duplicate deduplication and a per-execution copy. Empty/malformed inputs return Contract.SelectionInvalid before callbacks; otherwise successful but unresolved paths return Contract.SelectionNotFound. Existing rule failures take priority (including cascade stops). Parent selection preserves full subtree semantics; leaf skips ancestor ordinary rules and sibling conditions/getters. Concrete fluent children propagate selection while opaque children remain whole-only. Null ancestors or absent indexes are unresolved; wildcard visits reached non-null elements. Named root RuleSets keep default child RuleSets.
- L4 — Retain cancellation as control flow; no validation exception on invalid input. Selected contextual APIs use existing caller data/culture. Standard synchronous validation remains conservative for validators declaring any async rules. No unsupported performance or coverage claim.
