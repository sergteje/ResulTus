# EVO-202 — mediator-selective-pipelines

Objective: Opt-in selective pipeline behaviors; marker constraints or explicit request type; preserve default and existing ordering; minimal new shape only if needed.
Branch: feat/evo-202-mediator-selective-pipelines
Delivery: independent PR and release once verified.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved feature from EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented locally; CI pending | — |
| T2 | S1,S3 | documentation, API gate and tests | Prepared; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base eadd8686155e6deccfea21cd41b22fb8f8f89e9c.
- L3: Chosen bounded per-component repeatable PipelineFilterAttribute. Non-generic request/base/interface or exactly directly applied attribute marker, with assembly-qualified identity. OR inclusion and exclusion precedence; same marker on both sides, invalid markers or unsupported components report RESULTMED007. Module selection and existing response/constraint/order rules remain unchanged. No new generic shape without evidence.
- L4: Wrote Roslyn tests first, then generator extraction and compile-time pre-closure eligibility, public API attribute, docs/skills/changelog, candidate API snapshot and isolated packed consumer. Local SDK unavailable; no RED/GREEN, AOT or performance claim. Existing pipeline dispatch source is unchanged apart from selected component set; benchmark measurement remains pending. Generator still emits one dispatcher file (fine-grained per-plan output caching deferred).
- L5: Issue #222. Rechecked original edit surface against main ceee789fbc3bc371bf79146db254961e36341ff5; no intervening changes in affected files. CI pending.

- CI 51906449472: functional tests passed; runtime attribute coverage failed the 90% gate. Added direct constructor, marker, include/exclude and null-marker contract tests; rerun required.
