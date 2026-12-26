# EVO-301 — validation-incidents

Objective: Opt-in structured severity/context and partial validation; preserve existing failure contract and warning-only report separately if needed.
Branch: feat/evo-301-validation-incidents
Delivery: independent PR, no release without verification.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved initial independent slice of EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented; CI pending | — |
| T2 | S1,S3 | documentation, API gate and tests | Docs and candidate API snapshot authored; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Initial parallel slice; reference main 8b1bc844ad1bb63e7e4d3357cad270aceadad777.
- L3: Split EVO-301 into an opt-in report first (301a) and property-selective DataAnnotations separately (301b). The report wraps the unchanged `ValidationIssue` value with explicit severity and rejects default/null issues; warnings stay in the report. An explicit error projection rejects empty/warning-only reports to prevent accidental failure conversion. Path matching is ordinal; subtree boundaries are dot and opening bracket, with empty path reserved for object-level incidents. No existing validation behavior or serializer contract is changed.
- L4: Acceptance cases were written before product code. Local SDK is unavailable, so test execution remains pending CI; no RED or GREEN claim.
- L5: Implemented the opt-in report, path queries, error-only projection, public API candidate snapshot, tests and docs. Existing types, adapters and package version unchanged. The snapshot is authored from the published surface rendering format and must still be checked by the actual ApiSnapshot tool in CI; local dotnet is unavailable.
- L5: Owner explicitly authorized issue/PR/merge/release cycle: “Si”. Issue #214. CI required before integration.
