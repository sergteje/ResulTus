# Issue #246 — 246b
Objective: Add flat result-returning Task/ValueTask exception capture with explicit classifier in Core.
Branch: feat/issue-246b
Delivery: issue #246, independent PR and release once verified.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved feature evolution.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented; CI pending | — |
| T2 | S1,S3 | documentation, API snapshot and packed consumer | Candidate ready; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base fac89bd55bfc9aa00e17b8536d5918512e8ae163. Scope #246 only; #247 handled separately.
- L3: Tests first. Four minimal mapper-required unit/value overloads, with separate names for Task and ValueTask. Returned results are not wrapped or classified. Non-cancellation errors use the explicit mapper; cancellation propagates as in existing TryAsync. No retries, dependency, or EF.
- L4: SDK unavailable locally. Static review and API snapshot candidate only; CI compilation, tests and packed consumer verification pending. No version bump or performance assertion.

- L5: Verified the prior local changes on resume; added regression checks for asynchronously thrown cancellation and for cancellation requested during an operation that nonetheless returns a result (the existing cooperative TryAsync contract does not add a post-await cancellation check).
