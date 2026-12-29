# Sixth audit — fluent contract cancellation boundaries

**Objective.** Resolve #318 (F06-02): honor caller cancellation even when a fluent condition skips a rule or chain.
**Branch.** `audit6/contracts-validation-boundaries`  
**Delivery.** Scoped fix and public regression tests; merge, package version and publication remain with the owner.  
**Runner.** `dotnet test tests/ResulTus.Contracts.Tests/ResulTus.Contracts.Tests.csproj -c Release`, targeted regression filter and full Release CI across .NET 8–11.

## Specs

**S1 — Owner request.** “Pues venga ha crear las issues y los subagentes a resolver las issues”

- #318: a callback that cancels the caller token must not silently return a successful or failed validation if its condition skips the final rule or chain.
- CV-5, CV-23, CV-42–45: cancellation propagates as `OperationCanceledException`, conditions remain lazy and short-circuit in declaration order, and ordinary validation/cascade/message behavior remains intact.

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | Public deterministic regressions for condition cancellation and callback ordering | Implemented | Pending |
| T2 | S1 | Correct the fluent evaluator boundaries without changing the public surface | Implemented | Pending |
| T3 | S1 | Focused and complete Release verification; package changelog coordinated with #317 | Pending CI (SDK unavailable) | Pending |

## Log

L1 — Pues venga ha crear las issues y los subagentes a resolver las issues

L2 — Baseline `45515f03eebd229c011d09ae0a49c3f31d43e80a`. A false validator-group or rule condition bypasses post-predicate cancellation checks; `ContractValidator.EvaluateAsync` can return accumulated errors or success. Direct property getters and failure-message callbacks can also cancel between checkpoints. Fix caller-token observation at dispatch boundaries, respecting ordinary conditions and cascade.

L3 — Added eighteen deterministic public-interface test cases covering final false conditions, prior accumulated errors, context and cascade, repeated true conditions that cancel, getter and failure-message cancellation, predicate ordering, lazy short-circuiting, per-call caching and original exception identity. Repeated `When` conditions retain individual predicate references rather than hiding later callbacks inside a composed delegate; the evaluator applies existing cache semantics to each predicate, preserving the CV-45 once-per-scope contract. Model conditions still precede property reads and value conditions. The separate #317 fix confines value-condition caching to each property chain.

L4 — `git diff --check` passes. The focused Release test command cannot start (`dotnet: command not found`); no local runtime or compile result is asserted. Full net8–11 CI, packed consumers and coordinated changelog remain parent-owned. No version, tag, or public API changes.
