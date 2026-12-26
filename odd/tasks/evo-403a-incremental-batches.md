# EVO-403a — incremental bounded batches
Objective: yield bounded snapshots and collecting reports with zero-based global offsets.
Branch: feat/evo-403a-incremental-batches
Delivery: issue #264, independent PR, later release after validation.
Test runner: dotnet test tests/ResulTus.Collections.Tests -c Release; full CI matrix.

## Specs

- S1 — Owner: “Genial, oye sigue acabando con todo lo de ResulTus que el agente del chat parece que no está disponible”. Continue the approved functional evolution.
- S2 — Owner: “Ojo lanzar una excepción no puede ser salvo para casos excepcionales para todo lo demás patrón result + ROP”. Collect expected failures as results; cancellation and exceptional programming/technical faults propagate.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected collection extensions | Implemented; CI pending | — |
| T2 | S1,S2 | docs, API snapshot and packed consumer | Candidate ready; CI pending | — |

## Log

- L1: “Genial, oye sigue acabando con todo lo de ResulTus que el agente del chat parece que no está disponible”
- L2: Issue #264; current Architecture consumer reads a bounded import stream into a list. Independent batch snapshots and offsets make a larger import incremental.
- L3: Defined tests for 0/1/N/N+1, 100,000 rows, early break, cancellation, global positions, independent snapshots, argument validation and parallel ordering before publishing the branch. Reuse existing traversal cores; batch is read completely before processing, no overlap with next batch. No dependencies or version bump.
- L4: Local computer permission profile is read-only. Focused and complete CI pending; managed heap samples recorded by tests for 10k/100k inputs, with deterministic structural bounds asserted. No fabricated performance numbers or benchmark claims.
