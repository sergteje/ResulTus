# EVO-303a — top-level generic contract generation
Objective: Generate validators for accessible top-level generic contracts with type parameter and constraint handling; preserve existing nested and unsupported-form diagnostics.
Branch: feat/evo-303a-generic-contracts
Delivery: issue #242, independent PR and release once verified.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved feature from EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected generator | Implemented; CI pending | — |
| T2 | S1,S3 | documentation and consumer tests | Candidate ready; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base 3a4f0e043e389a7f2fdfcb1bf9501cf6f208e3b8.
- L3: Issue #242. Authored compile/run tests before generator changes. Rendered Roslyn type parameter and constraint information directly with arity-specific hints and metadata collision checks; no reflection, new dependency or public library API changes.
- L4: Bounded first increment: generic child composition receives RESULTCONTRACT001, and unsupported ref-like shapes/constraints and generated-name collisions are diagnosed. Null checks for bare unconstrained type parameters are static, not runtime string introspection. Length/range on bare parameters require concrete types; equality and statically provable ordering are supported.
- L5: dotnet SDK is unavailable locally. Static review only; compile/run tests, coverage and AOT/trimming are pending CI; no version bump or performance claims.
