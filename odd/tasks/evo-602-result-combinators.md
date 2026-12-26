# EVO-602 — result-combinators

Objective: Add smallest useful, non-duplicated typed-tier Zip/Combine and/or LINQ query syntax operators with first-error semantics. Keep Core unchanged.
Branch: feat/evo-602-result-combinators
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
| T2 | S1,S3 | documentation, API gate and tests | Prepared; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base eadd8686155e6deccfea21cd41b22fb8f8f89e9c.
- L3: Inventory confirmed the value tier already has tuple Combine, all tiers have Map/Bind, and neither value-bearing tier has query Select/SelectMany. Added typed Combine tuple and selector (no Zip synonym), Select alias and three-argument SelectMany in both value-bearing tiers. No unit query, Where, async overload, ORM, or Core change; independent typed Combine receives already evaluated inputs, SelectMany defers the second step. First failure and null typed error are preserved.
- L4: Acceptance tests were authored before product code, including 2×2 combination, selector counts, query syntax with two/three from clauses, short-circuit and exception/cancellation propagation, overload resolution with ordinary LINQ, named tuple and warm allocation probes. Public API snapshot is manually derived from Surface.cs and must pass CI. No local SDK/compiler; test execution, actual allocations, snippet gate and package validation remain pending. No benchmark performance claim.
- L5: Issue #220. Rechecked original edit surface against main ceee789fbc3bc371bf79146db254961e36341ff5; no intervening changes in affected files. CI pending.
