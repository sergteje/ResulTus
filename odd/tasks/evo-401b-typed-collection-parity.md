# EVO-401b — typed-collection-parity

Objective: Typed partition/first failure/all succeeded parity. Preserve typed null errors, iteration count and short-circuit; prefer Try for no error on empty.
Branch: feat/evo-401b-typed-collection-parity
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
- L3: Issue #229. Added tests before implementing the extension methods. Three overloads per operation, using ArrayPool for a single-pass typed partition (exact arrays; references cleared on return), and early exit for inspection operations. No error sentinel: the boolean is authoritative, even for nullable errors.
- L4: Candidate reflection surface checked against the snapshot renderer; updated documentation, package skill, changelog, and the isolated packed consumer. Local SDK unavailable; Release tests, generated API verification and packed consumer execution must pass in CI. No claimed performance measurement.
