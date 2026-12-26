# EVO-101 — mapper-update

Objective: Existing destination mapping only; preserve identity, ignore rules and null semantics. No struct destination, implicit merge, or ORM.
Branch: feat/evo-101-mapper-update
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
| T2 | S1,S3 | documentation, API gate and tests | Implemented; CI and benchmark pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Initial parallel slice; reference main 8b1bc844ad1bb63e7e4d3357cad270aceadad777.
- L3: MVP selects the void/two-parameter shape only. Roots are checked, assignments use the existing member plan; null source values are assigned only to nullable targets or omitted by `[MapSkipNull]`. Existing ignored/conditional destinations remain untouched. Back-edges through the updated root are not supported. Creation contracts unchanged. No ORM.
- L4: Added harness tests, packed-consumer update probe, API signature manifest, documentation, skill guidance, and two existing-destination benchmark rows. Local environment has no .NET SDK; build, test, snapshot, AOT, and performance claims are all pending CI/measurement. AOT sample update is isolated and must be applied on top of the mediator change if that PR lands first.
- L5: Owner explicitly authorized issue/PR/merge/release cycle: “Si”. Issue #212. CI required before integration.
- L6: Added the isolated mapper Native AOT smoke probe after Mediator integration. CI must exercise the update path before merge; benchmark measurement remains pending.
