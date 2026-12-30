# Mutation pilot: existing Match contract tests (#329)

Objective: include the existing callback contract tests in the scoped Result.cs pilot and assert the unit result type directly.
Branch: quality/mutation-result-match-tests. Delivery: independent test/tooling PR, no release.
Test runner: Stryker 5.2.0 VSTest net10 Release on an isolated xUnit 2.9.3 clone and standard Release CI.

## Specs

- S1 — "Sigue macho sin pausa"
- S2 — Reuse existing MatchContractTests unchanged and exercise the unit ResultType outcome contract for success and failure.
- S3 — Preserve reports and disclose the exact subset; do not compare scores as though different test selections were identical. Do not silently substitute async cancellation semantics.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Inspect survivors and existing tests | S1,S2 | Pilot JSON and test inventory | Done | this change |
| T2: Expand test subset and trigger | S2,S3 | Clone-only runner configuration | Implemented | this change |
| T3: Execute pilot and standard CI | S2,S3 | Actions | Pending | — |
| T4: Triage remaining async mutants with faithful v3 coverage | S2,S3 | Follow-up | Pending | — |

## Log

- L1 — "Sigue macho sin pausa"
- L2 — Pilot run 52610488639 produced 75 survivors, including Match null guards already asserted by MatchContractTests, and the ResultType literal already observed by Logging integration tests. Most remaining survivors lie in async methods excluded from the isolated runner. Add a direct Core outcome-contract assertion rather than claiming the integration assertion was absent. The different test selection prevents direct score comparison.
