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

- L4: Exact release candidate synchronized from main `0a5ecb2a3b30fad7e92710bbc1715c294165fc58` via branch-only PR #260. Official NuGet indexes and GitHub tags confirm all five Created versions publicly available and tagged at `fac89bd55`, all seven unattempted versions absent, with package identities and versions matching main project files. Of the seven unattempted project inputs only Extensions changed: reviewed #248 `RecoverResultAsync` is included in its never-uploaded 1.9.0 candidate and changelog. Collections #250 changed source after its already-published 1.9.0, which stays excluded and must receive a new version separately. Candidate reverified through exact CI; no original artifact upload or republish.
