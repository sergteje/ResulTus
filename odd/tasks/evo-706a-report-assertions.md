# EVO-706a — Indexed and validation report assertions

Objective: add typed indexed outcome and path/code report assertions for issue #288.
Branch: feat/evo-706a-indexed-assertions. Delivery: feature PR. Runner: Release CI.

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "A eso EF No nada relacionado con entity framework, lo odio"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Add indexed failure and report path/code assertions | S1,S3 | source and API | Implemented; CI pending | PR |
| T2: Test order, duplicates, null and cancellation | S1 | tests | Implemented; CI pending | PR |
| T3: Docs, packed consumer and API snapshot | S1 | docs and tests | Implemented; CI pending | PR |
| T4: Verify applicable Arquitectura import scenario after publication | S2 | consumer | Pending release | — |

## Log

- L1: "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- L2: Issue #288. Existing contract path/code, Task/ValueTask result assertions inspected; this addition addresses ordered value or typed result lists and ValidationReport. No dependency added.
- L3: Arquitectura master odd/tasks/lab-import-readers.md specifies one-based logical records and terminal import failure. Assertion indexes are zero-based; conversion is explicit. No claim that this alone verifies the real import integration.
- L4: Added shared-error lists for the Arquitectura reader's Result<T> shape. Buffered test reports must remain bounded.\n- L5: SDK unavailable locally. CI, snapshot and packed consumer remain to be verified.
