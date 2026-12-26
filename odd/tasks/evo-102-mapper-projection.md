# EVO-102 — mapper-projection

Objective: Opt-in provider-agnostic expression projection. MVP restricted structural mapping only; no reflection or materialization; no ORM or SQL promises. Preserve create/update.
Branch: feat/evo-102-mapper-projection
Issue: #228
Delivery: independent PR and release once verified.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved feature from EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented; CI pending | — |
| T2 | S1,S3 | documentation, API gate and tests | Implemented; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base ceee789fbc3bc371bf79146db254961e36341ff5.
- L3: Tests written before extraction/rendering changes. Opt-in projection uses the parameterless expression signature, reuses construction and member/config resolution, restricts conversions to scalars, and emits structural conditional guards rather than runtime helpers. Consumer test exercises IQueryable.Select and inspects exact quoted expression and expression-node kinds.
- L4: Nested object construction, collection projections, custom converters and cycles rejected with RESULTMAP008. Root null handling remains the caller's responsibility. No runtime package API or attribute changed; public API snapshot unchanged.
- L5: No local dotnet executable (including standard paths); no test pass, benchmark or CI result claimed. Require standard solution, package-consumer/docs and API compatibility gates before merge. No performance claim.
