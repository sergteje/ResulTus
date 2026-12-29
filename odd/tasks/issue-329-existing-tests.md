# Result mutation pilot: existing exception tests (#329)

Objective: reduce artificial blind spots in the Result.cs pilot by adding unchanged existing synchronous exception-capture tests.
Branch: quality/mutation-result-existing-tests. Delivery: scoped CI/tooling PR, no release.
Test runner: Stryker 5.2.0 VSTest net10 Release, xUnit 2.9.3 in disposable clone.

## Specs

- S1 — "Sigue macho sin pausa"
- S2 — Reuse ResultTests.cs and ExceptionCaptureTests.cs without changing tests or the standard runner. Keep Error.cs pilot and coverage gates independent.
- S3 — Preserve reports and describe exact test selection; do not compare scores across different selections as equivalent.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Analyze survivor scope against existing tests | S1,S2 | Review previous Stryker JSON and test inventory | Done | this change |
| T2: Include compatible existing tests and path trigger | S2,S3 | Clone-only runner configuration | Implemented | this change |
| T3: Execute pilot and evaluate survivors | S2,S3 | Actions and full CI | Pending | — |
| T4: Evaluate xUnit v3-only async tests and broaden in isolation | S2,S3 | Follow-up | Pending | — |

## Log

- L1 — "Sigue macho sin pausa"
- L2 — #363 tested 101 mutants with ResultTests.cs alone: 8 killed, 93 survived. The actual existing ExceptionCaptureTests.cs targets synchronous Result.Try paths represented among those survivors. Reuse unchanged tests rather than claiming those survivors prove missing tests. Async contract files use xUnit v3 TestContext and cannot simply compile under the isolated v2 runner; do not silently substitute their cancellation semantics.
