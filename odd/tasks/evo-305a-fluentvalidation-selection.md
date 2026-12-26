# EVO-305a — Native FluentValidation selection and root context (#266)

**Objective.** Expose native selector and per-call root data without changing default validation or projecting arbitrary state.
**Branch.** `feat/evo-305a-fv-selection-266`
**Delivery.** Independent additive change, coordinated release later.
**Test runner.** `dotnet test tests/ResulTus.Validation.Tests/ResulTus.Validation.Tests.csproj -c Release`

## Specs

**S1.** "Existing adapter supports default Validate/ValidateAll; add opt-in RuleSet/property selection or explicit per-call context via native FluentValidation version APIs, isolated call context, preserve original code/messages/order and cancellation, no new library or custom rules engine."

**S2.** "Scope selection only; severity/advisory/custom-state mapping separate pending demonstrated need."

**S3.** "Acceptance: distinct rulesets/properties, per-call data and no cross-call contamination, sync/async/ValidateAll where required, default behavior equivalent, errors repeated/order/cancellation, C# packed consumer. ODD, API snapshot/docs, exact CI net8–11; no unsupported AOT claims."

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2 | Native selection and integration | done | this commit |
| T2 | S3 | Tests, API, docs, consumer | done | this commit |
| T3 | S1, S3 | Document native opt-in exception behavior and regressions | implemented; CI pending | this commit |

## Log

**L1 — Issue #266 (2026-12-26).** "Reference: EVOLUTION.md#evo-305; main 0a5ecb2. Existing adapter supports default Validate/ValidateAll; add opt-in RuleSet/property selection or explicit per-call context via native FluentValidation version APIs, isolated call context, preserve original code/messages/order and cancellation, no new library or custom rules engine. Scope selection only; severity/advisory/custom-state mapping separate pending demonstrated need. Acceptance: distinct rulesets/properties, per-call data and no cross-call contamination, sync/async/ValidateAll where required, default behavior equivalent, errors repeated/order/cancellation, C# packed consumer. ODD, API snapshot/docs, exact CI net8–11; no unsupported AOT claims."

**L2 — Decision.** Inspected the actual 12.2.0 package XML: `ValidationContext<T>.CreateWithOptions` accepts its public native `ValidationStrategy<T>`, including rulesets, properties and default-rule selection. Separate named methods avoid source ambiguity for existing cancellation-token calls with `default`. The original entry points preserve instance-based dispatch; opt-in calls create fresh contexts and shallow-copy root data per validator from a call snapshot; values remain caller-owned. Reuse aggregation and issue projection; no new dependencies, policy engine, severity/custom-state projection or additional AOT claim.

**L3 — Local verification.** .NET SDK 11.0.101, Release net11.0 full Validation suite: 76 passed, zero failed/skipped. Includes deterministic concurrent validator reuse with separate roots. Other framework, API, snippet and packed-consumer gates remain pending full CI.

**L4 — Review.** Verified FluentValidation 12.2.0 `ValidationStrategy<T>.ThrowOnFailures()` sets the context's failure-throw flag and native `AbstractValidator<T>` raises `ValidationException` when that flag is enabled. Explicit native throw requests retain their semantics; default/no-op options return failure results. Document and exercise all native opt-in forms without changing the engine or signatures. Local SDK unavailable in the review environment; wait for exact CI.
