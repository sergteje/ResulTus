# EVO-302 — validation-context

Objective: Immutable per-execution opt-in context for contracts/fluent validation, preserve existing rules/default validation. Small initial slice for typed context, no unsafe singleton state; selective dependencies later if needed.
Branch: feat/evo-302-validation-context
Delivery: issue #227, independent PR and release once verified.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved feature from EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented; CI pending | — |
| T2 | S1,S3 | documentation, API gate and tests | Candidate ready; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base ceee789fbc3bc371bf79146db254961e36341ff5.
- L3: Issue #227. Bounded EVO-302a. Tests authored before runtime source edits. Contextual APIs are additive named entry points to avoid ambiguous legacy null/default calls; direct predicates opt in to caller context, culture snapshots format direct-chain placeholders, and missing/mismatched context is explicit API misuse. Data is owned by caller and must be safe to share.
- L4: Reused per-execution condition state, no reader/writer state on configured validator, no reflection or ORM. Context-free entry points, rule set selection, cascade and async behavior are preserved. Nested context propagation, property-path selection, dependencies/cycle diagnostics, and benchmarks remain follow-ups.
- L5: Local dotnet SDK is unavailable; code and API candidate were reviewed statically. Test/coverage/API compatibility and AOT claims remain unverified pending CI; no version change.
