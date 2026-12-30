# Explicit injected child validators (EVO-303c / #334)

Objective: generated parent validators accept explicitly registered DI-bearing child validators, without runtime reflection or service locator.
Branch: feat/evo-303c-injected-child-validators. Delivery: independent #334 PR after exact hosted proof; no release or version change.
Test runner: existing Release xUnit v3/VSTest, all supported target frameworks; compiler/packed/AOT matrix.

## Specs

- S1 — "Validadores generados con inyección de dependencias en hijos."
- S2 — Explicit generated constructor parameters for DI-bearing child validators; deduplicate same constructed child symbol across property/collection edges. Preserve direct injected rule argument order and existing parameterless generated snapshots.
- S3 — Respect generic containing scopes/constructed child type arguments/accessibility, stable path/order and sync/async cancellation. Reject unresolvable DI construction and constructor cycles with actionable RESULTCONTRACT diagnostics; no invalid generated parent source.
- S4 — Two independent real DI scopes with shared scoped rule across distinct children; explicit registration only, no lifetime inference, reflection or service locator in generated code. Existing runtime contracts unchanged.
- S5 — Real packed compiler consumer and supported AOT path; no production dependency/version change. Existing DI dependency only for Contracts tests, exact existing CPM version.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Agree constructor/lifetime model and reproduce limitation | S1,S2,S3,S4 | Existing #377 main, #334 | Design agreed; baseline witness green | 75cf2054 |
| T2: Generate explicit child validator wiring and diagnostics | S1,S2,S3,S4 | Contracts.SourceGenerators only | Implemented, proof green | fc6951cf |
| T3: Scope, generic, cycle and legacy regression tests | S2,S3,S4 | Existing Contracts tests | Implemented, proof green | 6db06533 |
| T4: Packed/AOT consumers, docs/skill/changelog | S1,S4,S5 | Existing supported surfaces | Implemented, proof green | aea20583 |
| T5: Validate exact candidate | S1–S5 | Hosted proof and ordinary gates | Full proof/audit green; ordinary CI pending | 52f6b784, 4f2cf7c8 |

## Log

- L1 — "Validadores generados con inyección de dependencias en hijos."
- L2 — #377 actual main d695bd57cc84a6f5a21d9e5361d3cf2865bbd753 is green; #335 adapter delivery remains held until separately authorized Validation publication. Current ContractExtraction infers recursive asynchronous/injected requirements but rejects DI children with RESULTCONTRACT008 and emits static Instance calls for nested children. Generic automatic child composition was explicitly excluded from #286; the existing non-DI generic diagnostic remains unchanged.
- L3 — New DI-bearing parent constructors take a concrete generated child validator argument once per distinct constructed symbol (including collection/direct reuse). Own injected-rule argument sequence stays unchanged; append child dependencies in ordinal property encounter order. Child validators own their explicit injected dependencies; user registers rule and validators at compatible scoped lifetimes. No flattening/registration/scanning, runtime interface changes, static DI-bearing instances or lifetime inference. A DI-bearing generic child uses its constructed type and containing type arguments; non-DI generic composition remains outside this issue.
- L4 — Preserve static Instance and existing source for supported non-DI graphs. Detect cycles only in constructor dependency edges; reject inaccessible or unresolvable child construction with RESULTCONTRACT008. Paths, rule ordering and cancellation use the existing nested evaluation path.
- L5 — Existing Microsoft.Extensions.DependencyInjection 10.0.16 and Abstractions 10.0.16 (MIT) are already centrally pinned and used by Contracts.Mediator.Tests/AotSmoke. Add only the test project reference if needed for real scopes. net8–10 asset dependency graph is DI → Abstractions with no further transitives; net11 compatible fallback. No new package version or runtime dependency.

- L6 — Before generator implementation the isolated baseline witness [52641636531](https://github.com/sergteje/ResulTus/actions/runs/52641636531), exact head 75cf2054479cfaa1dde3974079232e9db1985117, ran one net10 test and passed (raw job 162904650264). A simple parent with DI child produced RESULTCONTRACT008, child source only, valid compilation; this reproduced the unsupported shape. Baseline witness and its workflow are not in the feature branch.

- L7 — First exact candidate proof [52642861011](https://github.com/sergteje/ResulTus/actions/runs/52642861011) built successfully, and both AOT jobs/docs passed. The test job 162908712516 reported two failures per Contracts target framework (217 pass, 219 total): the historical direct and inherited child rejection assertions still required RESULTCONTRACT008 for valid DI-bearing children. All six new cases passed. Converted those two existing tests, on their same direct/inherited fixtures, into successful compile and explicit constructor validation assertions (success and nested failure), preserving their underlying regression coverage. No product or gate change in this correction; rerun the full proof.

- L8 — Exact functional candidate 8344e8ff1bce943251c29976500cce83fa2f8c22, isolated proof 52f6b7845957896e49c89235046c344e745af655 differs only by a reusable CI wrapper. [Run 52643961139](https://github.com/sergteje/ResulTus/actions/runs/52643961139) passed all 12 jobs, including actual packed compiler consumers and Windows/Linux AOT. Raw job 162912416338: 9,257 passing tests, no failures or skips across 84 project/TFM combinations, zero build warnings/errors, Contracts 219 per net8–11 and 1115/1136 lines (98.15%). Coverage artifact 18197171665 SHA256 8a79ac13748f0c307d4887b20c7cb39c09f75fbc961978f03e1e7da3531120c9, exact packed feed 18197066039 SHA256 138f58d031803c9c382155279050348e6ab7364b61c0cf05c72ef851366cd285. Existing legacy direct and dependency-free validation tests pass; no ordinary runtime performance claim.
- L9 — Separate isolated restore audit [52645625814](https://github.com/sergteje/ResulTus/actions/runs/52645625814) exact audit head 4f2cf7c8913e49d2f88b035ba69a4ee8665d670f, raw job 162918037006, passed. Real NuGet restore enabled Audit=true/Mode=all. Resolved net8/9/10 DI 10.0.16 → Abstractions 10.0.16 only. net11 resolves DI 10.0.16 with Abstractions supplied by Microsoft.NETCore.App; explicit SDK packagesToPrune entry `(,11.0.32767]` confirms pruning. Unfiltered package report confirmed all four TFMs, independently requested direct/transitive vulnerability reports had zero advisory entries/no problems in all four. Earlier audit attempts showed correct restore but failed graph assumption (SDK11 pruning) and empty-result JSON shape; V3 explicitly verified both without changing product or ordinary gates. No dependency version or release change.
