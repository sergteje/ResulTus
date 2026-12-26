# EVO-201 — mediator-modules

Objective: Opt-in compile-time module selection; preserve existing default and no scanning.
Branch: feat/evo-201-mediator-modules
Delivery: independent PR, no release without verification.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved initial independent slice of EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented locally; pending CI | — |
| T2 | S1,S3 | documentation, API gate and tests | Updated snapshot; pending CI | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Initial parallel slice; reference main 8b1bc844ad1bb63e7e4d3357cad270aceadad777.
- L3: Chosen explicit typed markers and repeatable root selection. Unmarked components retain automatic participation; type marker overrides assembly; any inclusion allowlists marked modules; exclusion-only retains other marked modules. Contradictions or invalid markers are errors. Intentionally excluded request handlers yield informational RESULTMED005 rather than a missing-handler error. Empty explicit selection emits a registerable empty dispatcher. Tests were authored before implementation using the existing Roslyn multi-assembly harness; consumer and AOT sample extended. The local workspace has no .NET SDK, so no build, test, API regeneration or AOT claim is made; generated snapshots were manually derived from the exact base surface formatter and require CI verification.
- L5: Owner explicitly authorized issue/PR/merge/release cycle: “Si”. Issue #213. CI required before integration.
