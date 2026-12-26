# EVO-401 — collections-traverse-all

Objective: Indexed collection traversal report and typed errors; preserve fail-fast API and cancellation.
Branch: feat/evo-401-collections-traverse-all
Delivery: independent PR, no release without verification.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved initial independent slice of EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented, unverified | — |
| T2 | S1,S3 | documentation, API gate and tests | Prepared, unverified | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Initial parallel slice; reference main 8b1bc844ad1bb63e7e4d3357cad270aceadad777.
- L3: First subunit: preserve result order through the report list index; immutable list wrapper; no parallel or typed parity operators yet. Tests written before production code; no local .NET SDK, API snapshot manually derived from Surface.cs and must pass CI.
- L4: Independent static review confirmed snapshot shape and cancellation contract. Removed an avoidable extra async task per value-tier row by awaiting the selector directly in a shared generic core; added default/null, token forwarding and async disposal acceptance tests. No benchmark or CI claims.
- L5: Owner explicitly authorized issue/PR/merge/release cycle: “Si”. Issue #215. CI required before integration.

- L6: Added isolated packed consumer probes of typed synchronous and value-tier async traversal; fresh CI required. Earlier run's packed consumer runner was still installing AOT prerequisites.
