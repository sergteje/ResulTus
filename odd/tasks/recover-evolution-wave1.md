# Recover the unattempted evolution release batch

Objective: recover only the seven versions not attempted in Release 51941983600.
Branch: release/20261226-evolution-wave1-recovery. Delivery: new reviewed immutable batch. Runner: GitHub CI/Release.

## Specs

- S1 — "Revisa main por que ha fallado, hay 6 issues todavía sin tocar, asigna subagentes para su implementación"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Verify receipts, failure and public recovery | S1 | inline | Done | fac89bd55 |
| T2: Add a new manifest with unattempted versions only | S1 | inline | Prepared; CI pending | PR |
| T3: Verify each public package, mirror and tag | S1 | CI | Pending | — |
| T4: Advance baselines after public proof | S1 | inline | Pending | — |

## Log

- L1: "Revisa main por que ha fallado, hay 6 issues todavía sin tocar, asigna subagentes para su implementación"
- L2: Issue #253. Main CI 51941983582 succeeded. Release 51941983600 batch-publish stopped on Mapper indexing; first five Created receipts are immutable. Mapper read-only retry succeeded, including mirror and exact tag. No upload retry.
- L3: Seven members were not attempted. The new uniquely named manifest selects only those exact versions, with a freshly reviewed and verified candidate from the new commit. All seven tags absent; the existing preflight must prove no public versions and required public dependencies. No existing manifest edited, no version or baseline changed.
