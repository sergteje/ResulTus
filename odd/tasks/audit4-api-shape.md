# Strengthen API snapshot fingerprints

- Objective — resolve #180
- Branch — audit4/api-shape
- Delivery — independent tooling-only PR
- Runner — xUnit v3, Release, net8.0 through net11.0

## Specs

S1 — “Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | Type kind, base, interface, accessor and byref fingerprints | Implemented | This PR |
| T2 | S1 | Negative fixture and deterministic regeneration of 19 snapshots | Implemented | This PR |

## Log

L1 — Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura

L2 — The audit found the reflection renderer missing type/member contract details. Keep SDK validation active, and regenerate only tooling snapshots, with no package version or runtime edits.
