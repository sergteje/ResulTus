# Issue #246 — 246a
Objective: Add direct async unit/value binding and explicit reference nullable-success narrowing in Extensions.
Branch: feat/issue-246a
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
- L3: Tests first. Four direct receiver BindAsync overloads, covering unit/value input and output, using ValueTask callback delegates to avoid Task/ValueTask ambiguity. Preserve pre-await cancellation priority, original failure, and lazy callback semantics. No typed tier or general async-receiver API expansion.
- L4: RequireValue is opt-in and reference-type constrained; the factory runs only for a successful null. Ordinary success(null) remains valid. No EF or dependencies; Core TryResultAsync handled separately.
- L5: Initial source/test edits against fac89bd; shared files refetched from exact #248 head 6366fd9a87d0f4d510411d3704ae4f13042a4c47 and direct additions reapplied. All issue #247 changes preserved; deliver on that parent.
- L6: SDK unavailable locally. Static review and API snapshot candidate only; CI compilation, tests and packed consumer verification pending. No version bump or performance assertion.
