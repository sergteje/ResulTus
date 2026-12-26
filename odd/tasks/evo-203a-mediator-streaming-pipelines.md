# EVO-203a — streaming pipeline behaviors

Objective: Add a typed, opt-in streaming pipeline; preserve existing streaming API and no-behavior dispatch.
Branch: feat/evo-203a-mediator-streaming-pipelines
Delivery: Independent PR, CI verification and review.
Test runner: dotnet test ResulTus.slnx -c Release; packed-consumer and AOT smoke gates.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement approved EVO-203 from EVOLUTION.md; issue #243 requires lazy enumeration, ordering, effective cancellation, early disposal and module selection.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM integrations or additional dependencies.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Isolated work, compatible public surface and independent checks.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and typed stream contracts | Implemented; CI pending | — |
| T2 | S1,S2 | generator eligibility and lazy chain | Implemented; CI pending | — |
| T3 | S1,S3 | documentation, API snapshot, package and AOT smoke | Implemented; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Issue #243, base 3a4f0e043e389a7f2fdfcb1bf9501cf6f208e3b8.
- L3: New interface and delegate separate from unary pipeline. Reuse existing behavior order, generic matching, constraints, compile-time filters and module selection. Existing unwrapped streams retain the direct handler call. For streams with applicable behaviors, an async iterator combines dispatch and consumer cancellation, invokes the chain on first MoveNextAsync, streams without buffering, and disposes the enumeration. Behavior authors must forward cancellation and own downstream enumeration they open.

- L4: Wrote Roslyn tests for laziness, ordering, constraint/filter/module exclusion, early break and shortening behavior, pre-cancellation and cancellation of pending enumeration, empty and faulting streams, invalid filter, ambiguous interface and referenced metadata. Existing duplicate/no-handler tests remain applicable. Stream behaviors require classes (DI registration); value-type behavior instances and stream decorators are not part of this feature.
- L5: Added candidate API snapshot, docs and skills, packed consumer and AOT smoke consuming an opted-in stream and observing transformed values/disposal. Local SDK unavailable: no observed RED/GREEN, package build, Native AOT or benchmark measurement. CI required; no performance support claimed beyond generated code structure.
