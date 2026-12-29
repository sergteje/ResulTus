# Async mutation MTP experiment (#329)

Objective: investigate whether unchanged xUnit v3 async tests can exercise Result.cs mutations without substituting TestContext semantics.
Branch: quality/mutation-async-mtp. Delivery: draft experiment stacked on #371, not a release or a replacement for existing pilots.
Test runner: Stryker 5.2.0 preview MTP runner, xUnit v3 4.0.4, net10 Release, concurrency 1, disposable clone.

## Specs

- S1 — "Sigue macho sin pausa"
- S2 — Execute original async tests with xUnit v3 TestContext intact, and keep the standard test runner and gates unchanged.
- S3 — Require a specific, observable pre-cancellation mutant to be killed; preserve raw reports and do not claim a package baseline or MTP reliability from one witness.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Inspect upstream MTP limitations and existing async tests | S1,S2 | Official documentation and test inventory | Done | this change |
| T2: Isolate MTP runner and known mutant witness | S2,S3 | Clone-only tooling, no production dependency | Implemented | this change |
| T3: Run pilot, verify discovery, witness, logs and repeatability | S2,S3 | Actions | Pending | — |
| T4: Compare survivors with faithful standard xUnit v3 behavior and triage | S2,S3 | Follow-up | Pending | — |

## Log

- L1 — "Sigue macho sin pausa"
- L2 — Stryker's MTP runner is preview; upstream reports both false survivors and false kills in certain configurations. Use concurrency 1 and coverage-analysis off, retain evidence, require a killed first pre-cancellation check mutant (line 262) observed by an existing test, and treat any run as diagnostic only. The line-specific witness fails closed if the source changes. The test framework metapackage is changed only in the disposable clone to xunit.v3 4.0.4. No TestContext substitution. Stacked on #371 and must not merge before the parent.
