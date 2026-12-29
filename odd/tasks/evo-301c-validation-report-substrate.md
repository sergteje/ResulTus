# Validation report substrate (EVO-301c / #335, stage 1)

Objective: extend the existing Validation report with advisory information and explicit projection; deliver independently before adapters need its published API.
Branch: feat/evo-301c-validation-report-substrate. Delivery: independent substrate PR referencing #335 (not closing); no version/tag/release.
Test runner: existing Release xUnit v3/VSTest, all supported target frameworks, existing packed and mixed consumer gates.

## Specs

- S1 — "Informes que distingan errores y advertencias."
- S2 — Add Information and HasInformation, preserve existing report ordering, duplicate incidents, issue wire shape, Error/Warning numeric values and error-only projection.
- S3 — Explicit projection from completed validation Result with default Error and caller classifier; no ordinary validation behavior changes, reject unknown internal severities.
- S4 — Keep published consumers and adapters unchanged; source-compatible additive API, focused tests and actual reusable CI proof. No adapter changes until the substrate is independently delivered and available from public NuGet.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Decide substrate contract and release ordering | S1,S2,S3,S4 | #335 and #376 mixed graph | Design agreed | This document |
| T2: Add Information and explicit projection | S1,S2,S3 | Validation only | Implemented, proof green | 1a254c68 |
| T3: Tests, API snapshot and docs | S1,S2,S3,S4 | Existing Validation quality surfaces only | Implemented, proof green | 371becfc |
| T4: Validate exact candidate | S1–S4 | Hosted reusable proof / ordinary CI | Full proof green; ordinary CI pending | ca720a85 |

## Log

- L1 — "Informes que distingan errores y advertencias."
- L2 — #375 actual main 43368eabc903dbce188927a877875c570f803e49 is green. Combined #376 passed full reusable hosted proof, but real mixed package graph 52636323164 failed on public Validation 1.9.0. FluentValidation consumer build could not resolve HasInformation or Information (job 162886853583); Contracts candidate compiled but failed execution with MissingMethodException for ValidationReport.FromResult (job 162886854092). Contracts.Mediator passed.
- L3 — Split the previously tested Validation substrate into this independent PR; keep all Contracts/FluentValidation adapters and their fixtures unchanged. Information=2, HasInformation, explicit FromResult projection; default Error, existing invalid-severity rejection, order/duplicates and error-only conversion retained. No ordinary Result or Error wire-format changes.
- L4 — Dependent adapter work remains on hold in #376 until an independently authorized public Validation release can satisfy the new minimum package requirements. Do not weaken the mixed graph or claim #335 closed from this substrate alone.

- L5 — Exact functional candidate 9a8728d152b4b278fe3851378940657165ee577a and isolated proof ca720a85f8bbcfb077db8dfbbf5f73b33b771ebe differ only by a reusable CI wrapper. [Run 52637052431](https://github.com/sergteje/ResulTus/actions/runs/52637052431) passed all 12 jobs, including existing packed and compiler consumer/AOT matrix. Raw build/test job 162889327098: 9,233 tests, no failures or skips across 84 project/TFM combinations, zero build warnings/errors. Validation 114/114 (100%); unchanged FluentValidation 96/96 (100%), Contracts 1115/1136 (98.15%). Coverage artifact 18193223935 SHA256 0e710f3c38a51974f51cfe846bd337fe46ada9a7c453a172c44b5b17fdf16208, candidate packed feed 18193701684 SHA256 f5dc2f496d68351cb25b21765caa6f4d1ab24b06d1c43e325b3256311537bb6d. The candidate Validation package's own packed consumer exercises the new report; downstream adapters and their fixtures are unchanged.
