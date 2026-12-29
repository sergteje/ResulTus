# Audit 6 — FluentValidation cancellation boundaries (#319)

**Objective.** Surface caller cancellation consistently at async adapter boundaries, including empty sequences and non-cooperative validators, without changing ordinary validation or native exception semantics.
**Branch.** `audit6/fluentvalidation-cancellation`
**Delivery.** Independent patch candidate; merge, package version and publication coordinated by the owner after verification.
**Test runner.** `dotnet test tests/ResulTus.Validation.Tests/ResulTus.Validation.Tests.csproj -c Release`

## Specs

**S1.** "Pues venga ha crear las issues y los subagentes a resolver las issues"

**S2.** "Existing adapter supports default Validate/ValidateAll; add opt-in RuleSet/property selection or explicit per-call context via native FluentValidation version APIs, isolated call context, preserve original code/messages/order and cancellation, no new library or custom rules engine."

**S3.** "Acceptance: distinct rulesets/properties, per-call data and no cross-call contamination, sync/async/ValidateAll where required, default behavior equivalent, errors repeated/order/cancellation, C# packed consumer. ODD, API snapshot/docs, exact CI net8–11; no unsupported AOT claims."

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2 | Public async cancellation boundaries | implemented | pending coordinator commit |
| T2 | S1, S3 | Deterministic public regression tests, changelog, verification | implemented; CI pending | pending coordinator commit |

## Log

**L1 — Owner request (2026-12-29).** "Pues venga ha crear las issues y los subagentes a resolver las issues"

**L2 — Scope.** Issue #319/F06-03, audit commit `45515f0`: cancellation before empty aggregation, during enumeration or options selection, and when the final validator returns normally despite cancellation. Preserve sequential iteration, native `ThrowOnFailures`, ordinary result projection and cancellation-token identity. Existing S2/S3 derive from the owner's original issue #266 scope; no public signature change or new package dependency.

**L3 — Implementation.** Check the caller token before observable async work, after the root snapshot and native context selection, before/after validator enumeration, after every validator returns, and after enumerator disposal before producing the aggregate result. A normal completed operation retains its verdict; native exceptions are not caught or rewritten. Public regressions exercise all four aggregation forms and both single-validator forms using a deliberately non-cooperative validator and deterministic enumeration cancellation.

**L4 — Verification.** `git diff --check` passed. Attempted Release Validation test project; the local executor has no `dotnet` command (exit 127). Compilation and net8–11 regression execution, native exception behavior and packed-consumer gates remain pending exact CI; no package version changed.
