# Opt-in validation reports (EVO-301c / EVO-305b / #335)

Objective: preserve validation errors, warnings and informational incidents in explicitly requested reports without modifying ordinary Result, rule execution or validation adapters.
Branch: feat/evo-301c-305b-validation-reports. Delivery: independent #335 PR after full hosted proof; no release or version change.
Test runner: existing Release xUnit v3/VSTest, all supported target frameworks; existing packed/mixed consumers and API snapshots.

## Specs

- S1 — "Informes que distingan errores y advertencias."
- S2 — Reports preserve error, warning and information severity, field/path, code, message, original order and duplicates. Only errors block; unknown external severity maps to Error.
- S3 — Fluent Contracts projects an existing validation result through explicit caller severity selection, retaining built-in technical selection and dependency errors as blocking. No change to rule execution, cascade, dependencies or default Result.
- S4 — Opt-in FluentValidation report adapter preserves native severity, options, call-local context and cancellation. No automatic CustomState projection or arbitrary object metadata.
- S5 — Keep existing published APIs/behavior, no new dependencies; focused regressions, packed consumer, snapshots and full CI.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Decide reporting contract before adapters | S1,S2,S3,S4 | Existing #375 main + #335 | Design agreed | This document |
| T2: Add information and explicit report projection | S1,S2,S3 | Validation + Contracts | Implemented, proof pending | 72622af7 |
| T3: Map native severity with opt-in sync/async reports | S1,S2,S4 | FluentValidation adapter | Implemented, proof pending | 16f3c86f |
| T4: Regression, packed consumer, API snapshot and docs | S1–S5 | Existing quality surfaces | Implemented, proof pending | df78cbdb |
| T5: Validate exact candidate | S1–S5 | Hosted proof and ordinary CI | Pending | — |

## Log

- L1 — "Informes que distingan errores y advertencias."
- L2 — #375 is integrated on main 43368eabc903dbce188927a877875c570f803e49 with 12/12 CI jobs green, 9,217 tests passing. Existing ValidationReport preserves duplicate ordered incidents and separates error-only projection. Extend enum with Information=2, retaining existing values and reject undefined report severity as before.
- L3 — Contracts projects only the issues actually evaluated in existing validation results, with explicit classifier. Technical SelectionInvalid, SelectionNotFound and DependencyUnavailable remain errors; this does not add warning-aware cascade or change a dependency outcome. Existing Result stays failure for ordinary rules regardless of report severity.
- L4 — Native FluentValidation opt-in reporting maps Error/Warning/Info; unknown external values fail closed as Error. Existing Validate* methods are unchanged. Report execution runs each validator exactly once, with existing context semantics, ordered incidents and pre/post asynchronous cancellation. CustomState is not copied into the report because the existing report has no such field.
