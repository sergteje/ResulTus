# Mutation pilot: unit Result (#329)

Objective: measure a bounded second Core mutation slice on unit Result.cs with existing tests.
Branch: quality/mutation-unit-result. Delivery: independent manual/path-triggered pilot, no release.
Test runner: Stryker 5.2.0 VSTest net10 Release, xUnit 2.9.3 in disposable clone.

## Specs

- S1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- S2 — Test Result.cs only with unchanged ResultTests.cs; keep Error.cs pilot and coverage gates independent.
- S3 — Capture raw evidence and status counts, no blanket threshold; report limited scope and runtime.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Add independent bounded pilot | S1,S2 | script and workflow | Implemented | pending |
| T2: Run and triage actual evidence | S2,S3 | Actions | Pending | — |
| T3: Broaden after reviewing survivors | S3 | Follow-up | Pending | — |

## Log

- L1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- L2 — #329: Error.cs pilot records 10 of 10 tested mutants killed, limited to ErrorTests.cs and disposable xUnit 2. This next independently reported slice targets unit Result.cs using unchanged ResultTests.cs, not the complete Core suite. Existing runner mode is preserved because xUnit v3/VSTest previously failed to activate mutants. No measurement claimed before execution.
