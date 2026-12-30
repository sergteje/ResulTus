# Opt-in validation reports (EVO-301c / EVO-305b / #335)

Objective: preserve validation errors, warnings and informational incidents in explicitly requested reports without modifying ordinary Result, rule execution or validation adapters.
Branch: feat/evo-335-adapters-staged. Delivery: adapter-only source staging on exact current main; #376 remains unmerged until actual public minimum is verified. No tracked release or version change during this stage.
Test runner: existing Release xUnit v3/VSTest, all supported target frameworks; existing packed/mixed consumers and API snapshots.

## Specs

- S1 — "Informes que distingan errores y advertencias."
- S2 — Reports preserve error, warning and information severity, field/path, code, message, original order and duplicates. Only errors block; unknown external severity maps to Error.
- S3 — Fluent Contracts projects an existing validation result through explicit caller severity selection, retaining built-in technical selection and dependency errors as blocking. No change to rule execution, cascade, dependencies or default Result.
- S4 — Opt-in FluentValidation report adapter preserves native severity, options, call-local context and cancellation. No automatic CustomState projection or arbitrary object metadata.
- S5 — Keep existing published APIs/behavior, no new dependencies; focused regressions, packed consumer, snapshots and full CI.
- S6 — Owner: "Los nugets cuando acabemos con toda evo". Prepare the dependent feature completely without publishing; prove unpublished candidate graph separately, preserve the existing public compatibility gate, and declare the actual future Validation minimum before final integration/release.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Decide reporting contract before adapters | S1,S2,S3,S4 | Existing #375 main + #335 | Design agreed | This document |
| T2: Add information and explicit report projection | S1,S2,S3 | Validation + Contracts | Implemented, proof green | 72622af7 |
| T3: Map native severity with opt-in sync/async reports | S1,S2,S4 | FluentValidation adapter | Implemented, proof green | 16f3c86f |
| T4: Regression, packed consumer, API snapshot and docs | S1–S5 | Existing quality surfaces | Implemented, proof green | df78cbdb |
| T5: Validate original candidate | S1–S5 | Hosted proof and ordinary CI | Ordinary source proof green; real public mixed graph failed | 4061888c |
| T6: Stage only adapters onto current main | S1–S6 | Adapter product/tests/docs/packed and source AOT evidence | Source staged; exact proof pending | Current branch |
| T7: Prove unpublished dependency graph | S6 | Isolated candidate-only Validation + adapters and official other dependencies | Pending | Current branch |
| T8: Verify published minimum and final canonical mixed graph | S6 | Eventual owner-authorized coordinated release | Blocked until actual Validation release; no merge | Future |

## Log

- L1 — "Informes que distingan errores y advertencias."
- L2 — #375 is integrated on main 43368eabc903dbce188927a877875c570f803e49 with 12/12 CI jobs green, 9,217 tests passing. Existing ValidationReport preserves duplicate ordered incidents and separates error-only projection. Extend enum with Information=2, retaining existing values and reject undefined report severity as before.
- L3 — Contracts projects only the issues actually evaluated in existing validation results, with explicit classifier. Technical SelectionInvalid, SelectionNotFound and DependencyUnavailable remain errors; this does not add warning-aware cascade or change a dependency outcome. Existing Result stays failure for ordinary rules regardless of report severity.
- L4 — Native FluentValidation opt-in reporting maps Error/Warning/Info; unknown external values fail closed as Error. Existing Validate* methods are unchanged. Report execution runs each validator exactly once, with existing context semantics, ordered incidents and pre/post asynchronous cancellation. CustomState is not copied into the report because the existing report has no such field.

- L5 — Exact functional candidate b6e2a3223bdcf2ecceff40403569494e4e0af75b; isolated proof 4061888cfbd05a24cbaf4b80e9dfc87f342f6687 differs only by a reusable CI wrapper. [Run 52635006976](https://github.com/sergteje/ResulTus/actions/runs/52635006976) passed 12/12 jobs, including packed consumers, compiler matrix and AOT. Raw build/test job 162882483770: 9,253 tests, no failures or skips across 84 project/TFM combinations, zero build warnings/errors. Validation 114/114 (100%), FluentValidation 146/146 (100%), Contracts 1119/1140 (98.16%). Coverage artifact 18193397325 SHA256 8d655835f80d9d48a06be684cfb5943934cc8074018d08f8bd2203456618559b, packed feed 18193391051 SHA256 da4e50afdd49a094423e782b82fedd26f88de1d8e9c762a86d5af43fb1a93582. No ordinary evaluator change or performance claim.

- L6 — The original all-source proof was green but real [mixed run 52636323164](https://github.com/sergteje/ResulTus/actions/runs/52636323164) failed: current public Validation 1.9.0 lacks Information/HasInformation/FromResult, producing CS1061/CS0117 and MissingMethodException in the actual mixed consumers. Do not retry unchanged, pin a direct dependency in a consumer, or relax the public mixed gate. #377 merged only the independent Validation substrate, not the adapters.
- L7 — Owner: "Los nugets cuando acabemos con toda evo". The root authorized source-only staging and isolated future-candidate proof, not publication or committed package version changes. Current exact main `7e1aa44635e512ec9b9910df35456e361a4c2bd8` already contains #377 introducing the required APIs and a subsequent ValidationReport refactor. Preserve all six Validation substrate paths from current main. Stage 15 adapter paths from original #376, merge the small new report section into the independently updated current Contracts README, remove the duplicate substrate FromResult test and retain a distinct native empty-success regression. Add the source AOT Contracts information report assertion next to the existing fluent-invalid sample. Do not add a new Native AOT claim for the FluentValidation adapter.
- L8 — Committed versions remain Validation 1.9.0, Contracts 1.3.2 and Validation.FluentValidation 1.10.1. In a disposable proof runner only, use unique unpublished candidate prereleases corresponding to possible future additive Validation 1.10.0, Contracts 1.4.0 and FluentValidation adapter 1.11.0. Pack with package validation retained; all adapter nuspec framework groups must declare the exact candidate Validation minimum through the existing project reference; each independent consumer references only its selected candidate and restores prerequisite candidates transitively from a local proof feed. Other dependencies are official NuGet archives. Do not treat this as public compatibility. Actual final release requires authorizing Validation version/tag, verifying the official public archive, setting the genuine adapter minimum, revalidating the canonical public mixed graph, then merging/closing #335. No such release or merge is done here.
