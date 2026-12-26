# Issue #247 — result-returning async recovery
Objective: Add result-returning asynchronous recovery for single-error Result<T>, preserving original/fallback errors, explicit call-site eligibility and existing cancellation.
Branch: feat/result-returning-recovery
Delivery: issue #247, independent PR and release once verified.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved feature evolution.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected Extensions source | Implemented; CI pending | — |
| T2 | S1,S3 | documentation, API snapshot and packed consumer | Candidate ready; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base fac89bd55bfc9aa00e17b8536d5918512e8ae163. Scope #247 only; #246 Extensions overlap review separately.
- L3: Issue #247. Named the result-returning method RecoverResultAsync to avoid introducing ambiguous null/default/throw-only lambdas in existing RecoverAsync calls. The Task adapter delegates to the single ValueTask implementation, matching the typed tier's existing cancellation and failure propagation.
- L4: Tests first; caller keeps error eligibility explicit, original failures and alternate result values/errors preserved, no new dependency or core edit. Source and recovery are each awaited once; no retries or catches.
- L5: #246 inventory at base confirms single-error and unit BindAsync only support async receivers/value output, RequireValue absent, TryResultAsync absent (core scope). Neither overlaps the new method.
- L6: dotnet SDK is unavailable locally; code and API candidate were reviewed statically. Tests, coverage, API/packed consumer gates pending CI; no version bump or performance/AOT claims.
