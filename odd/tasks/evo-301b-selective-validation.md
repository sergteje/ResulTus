# EVO-301b — selective-validation

Objective: Opt-in selected property DataAnnotations validation, explicit validation semantics and safe selection; preserve existing full validation contract.
Branch: feat/evo-301b-selective-validation
Delivery: independent PR and release once verified.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved feature from EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented, unverified | — |
| T2 | S1,S3 | documentation, API gate and tests | Prepared, unverified | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base eadd8686155e6deccfea21cd41b22fb8f8f89e9c.
- L3: Chosen distinct opt-in `ValidateAnnotationProperties<T>(params string[])` API returning the existing typed result; whole validation unchanged. Exact runtime-type descriptor names, first validate and snapshot all names, reject null/empty/unknown/duplicate selection. Only top-level properties; class-level attributes and IValidatableObject deliberately excluded, selected Compare and custom attributes receive full instance. Preserve explicit member names/order/duplicates, fallback to selected field. Tests authored before product code. SDK unavailable locally: no RED/GREEN claim. Candidate public snapshot derived from Surface.cs and must pass CI.
- L4: Issue #221 opened; branch and CI pending.
