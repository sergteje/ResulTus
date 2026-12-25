# Reject ambiguous pipeline components

Objective — Prevent silent omission of request/response pairs in generated behavior and decorator pipelines.

Branch — audit4/mediator  
Delivery — one PR closing #166  
Runner — xUnit v3 Release, net8.0 through net11.0

## Specs

S1 — “Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| R01 | S1 | #166 Block ambiguous behavior and decorator shapes with RESULTMED003 | Implemented | This PR |

## Log

L1 — Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura

L2 — Regression tests reproduced missing diagnostics on source and metadata for both component kinds. Reject a multi-interface component explicitly rather than add ambiguous dispatch semantics; preserve single-pair and supported open-generic pipeline behavior.
