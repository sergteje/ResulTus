# Correct false positives in unit result assertions

Objective: fix #224 without changing the existing diagnostic contract.
Branch: fix/evo-701-testing-assertion-analyzer. Delivery: independent PR. Runner: Release CI.

## Specs

- S1 — "Continua": continue the approved functional evolution and address consumer regressions.

Issue #224 requires RESULT001/RESULT008 to recognise the official unit success assertion without exempting unchecked nested payloads, lookalikes or unawaited assertions.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Tests against actual Testing assembly | S1 | inline | Implemented; CI pending | PR |
| T2: Narrow semantic exception and documentation | S1 | inline | Implemented; CI pending | PR |

## Log

- L1: "Continua"
- L2: Unit assertions return the checked result; generic payloads may themselves be unchecked results. No Analyzers runtime dependency on Testing is introduced.
- L3: Local .NET SDK unavailable; all verification runs in CI.
