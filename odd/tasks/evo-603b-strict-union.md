# EVO-603b — opt-in strict union JSON reading

Objective: Add per-converter recognized-member duplicate and contradiction validation, plus an independent unknown-member policy for Option, Either and Union JSON. Preserve compatible reading by default and fixed writing.
Branch: feat/evo-603b-strict-union
Delivery: independent PR and release once verified, issue #245.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement approved EVO-603 Union scope.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected converters | Implemented; CI pending | — |
| T2 | S1,S3 | documentation, API gate and tests | Implemented; CI pending | — |

## Log

- L1: “Perfecto pues al lío”.
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base fac89bd55bfc9aa00e17b8536d5918512e8ae163. Issue #245.
- L3: Tests first. Immutable per-converter flags reject recognized duplicates, contradictory None payloads, and optionally unknown envelope members. Strict combines the first two; existing Either/Union branch rules remain mandatory. No recursive payload checking, no change to default last-valid reading or writing.
- L4: Explicit factory/registration and closed metadata constructors carry the policy. Identical registration does not duplicate the factory; conflicting policies throw. A test-only Serialization project reference exercises composition, with no new package/runtime dependency.
- L5: Candidate API snapshot, docs, package skill, changelog, isolated packed consumer and AOT smoke metadata route updated. Local SDK absent; Release tests, snippet gate, API generation, packed consumer, trim/AOT smoke must pass in CI. No benchmark or measured numbers claimed.
