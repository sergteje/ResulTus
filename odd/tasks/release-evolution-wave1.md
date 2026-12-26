# Publish the first functional evolution batch

Objective: release independently versioned packages from the integrated and reviewed wave.
Branch: release/20261226-evolution-wave1. Delivery: batch release manifest with exact SHA; runner: GitHub CI/Release.

## Specs

- S1 — "Bien bien que no decaiga, estás encargado de que todo vaya fluyendo sin prisa pero sin pausa. Cuando un subagente no esté haciendo nada pásale otra issue o PR"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Verify integrated packages, versions and tag absence | S1 | inline | Done; registry preflight pending | PR |
| T2: Bump versions, changelogs and one ordered manifest | S1 | inline | Done; CI pending | PR |
| T3: Verify public package, symbols, mirror and GitHub release | S1 | CI | Pending | — |
| T4: Advance published minor baselines in separate change | S1 | inline | Pending public proof | — |

## Log

- L1: "Bien bien que no decaiga, estás encargado de que todo vaya fluyendo sin prisa pero sin pausa. Cuando un subagente no esté haciendo nada pásale otra issue o PR"
- L2: All nine pending PRs passed all 12 CI jobs and dependency review and were integrated. The manifest orders Validation before Contracts and AspNetCore, runtime libraries before compiler companions; existing baselines are untouched.
- L3: No new performance claims; performance measurements remain pending. Preflight checks exact public version absence and dependency prerequisites before publishing. Never rerun a publishing job if a receipt already exists.
