# EVO-337 — Explicit union variant mapping

Objective: generate exhaustive, explicitly declared variant-to-variant mappings for generated Union wrappers.
Branch: feat/evo-337-union-variant-mapping
Delivery: one feature PR for #337; no release or runtime dependency.
Test runner: dotnet test ResulTus.slnx -c Release; packed consumers and AOT CI.

## Specs

- S1 — "Sí, implementa este mapeo". Owner approved explicit [MapConverter] per exact source and destination nested variant, direct Match and From factories, no name inference.
- S2 — #337: "Generate direct Match/discrimination, evaluate active variant once, support compatible custom/fallible conversions, short-circuit exact errors and preserve exception propagation."
- S3 — #337: "Diagnose missing/ambiguous variants, inaccessible or incompatible targets, generic/nested symbols. No mandatory reference to Union in Mapper runtime; emit only if consumer already opts in. Keep ordinary mapping output/diagnostics stable."
- S4 — #337: "Packed consumer without Union still works; explicit Union consumer compiles on supported hosts and AOT; compare generated fixtures."

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| Freeze contract | S1–S4 | Inline | Done | this document |
| Generate exhaustive branch mapping | S1–S3 | Mapper generator | Pending | — |
| Exercise generated code, diagnostics and compatibility | S1–S4 | Tests and packed fixtures | Pending | — |
| Document feature and validate gates | S1–S4 | Documentation and CI | Pending | — |

## Log

- L1: "Sí, implementa este mapeo".
- L2: No opt-in attribute or runtime API. A union pair selects the new path only when at least one existing explicit converter maps an exact source nested variant to an exact target nested variant (or matching Result tier). Reject incomplete/ambiguous mappings, incompatible converter target and conflicting whole-union converter. Never infer by names or reflection. Ordinary behavior stays unchanged outside explicit opt-in.
- L3: User-approved test-only reference to existing Union generator if needed; no new NuGet or runtime dependency.
