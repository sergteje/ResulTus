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
| Generate exhaustive branch mapping | S1–S3 | Mapper generator | Implemented | d20e14a8 |
| Exercise generated code, diagnostics and compatibility | S1–S4 | Tests and packed fixtures | V2 verified | 7a25eb32 |
| Document feature and validate gates | S1–S4 | Documentation and CI | V2 verified; ordinary PR CI pending | 7a25eb32 |

## Log

- L1: "Sí, implementa este mapeo".
- L2: No opt-in attribute or runtime API. A union pair selects the new path only when at least one existing explicit converter maps an exact source nested variant to an exact target nested variant (or matching Result tier). Reject incomplete/ambiguous mappings, incompatible converter target and conflicting whole-union converter. Never infer by names or reflection. Ordinary behavior stays unchanged outside explicit opt-in.
- L3: User-approved test-only reference to existing Union generator if needed; no new NuGet or runtime dependency.

- L4: V1 candidate a2789cd3 proof-only commit f3f3feaf, run 52671957149, all 12 jobs passed; 167/167 Mapper tests per net8–11, 19 runtime coverage gates >=90%, Mapper runtime 40/40, 25 package skills and 253 snippets valid. Packed isolated Mapper and generator consumers restored exactly two packages each, no Union; aggregate opt-in consumer and Windows/Linux AOT/trimmed assertions passed. Evidence is historical V1, not final candidate.
- L5: Independent review found overly broad ambiguity counting across unrelated destination types. Count only compatible explicit variants in the selected destination Union (missing or wrong-target selection remains zero; multiple compatible selections remain ambiguous). Add a two-destination plus unrelated converter regression. Whole-union conflict remains exact source-to-selected destination (including selected Result wrapper for fallible mapping). Revalidate all gates on the final integrated candidate.

- L6: Integrate exact current main bfbdd8dd0d1223911b05d1929239d358e086d269 before final proof. Preserve all intervening upstream changes, including AotSmoke workflow assertions; insert only this feature's distinct check and declarations. The final reusable CI run must verify this resulting tree before PR creation.

- L7: Integrated V2 candidate 7a25eb32136afa4be0154e2935b279b8bff57258, isolated proof head 73c2e607d90e0ae86d0cc31f79b25fd7f412fa33 (only the proof workflow differs), run 52680526466: 12/12 jobs passed. Mapper suite 168/168 on each net8, net9, net10 and net11, with zero failures or skips; net10 coverage run also 168/168. All 19 measured runtime packages met 90%; Mapper runtime 40/40 lines (not generator coverage). The dual-destination regression is included. Packed local consumers restored exactly two packages each for Mapper and Mapper.SourceGenerators without Union; the explicit aggregate consumer and packed trimmed/Native AOT assertions passed. Local feed artifact 18210673868 SHA256 c2859b66c7a8736a70f73dbf5948b92998c0e326c99f1882f0d3e774bb4f2ded. Windows trimmed and Native AOT, Linux Native AOT, all seven compiler host/target jobs, documentation, 25 package skills and 42 documents/256 snippets passed. No package published; ordinary PR CI remains required.
