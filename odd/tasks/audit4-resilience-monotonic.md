# Fourth audit — resilience-monotonic

Objective — Classify typed null failures and use monotonic elapsed timestamps for circuit and rate-limit windows.  
Branch — audit4/resilience-monotonic  
Delivery — a scoped pull request closing issue(s) #175, 176  
Runner — xUnit v3, Release, net8.0 through net11.0

## Specs

S1 — “Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | #175, 176: deterministic regression and fix | Implemented | This PR |
| T2 | S1 | Package changelog | Implemented | This PR |

## Log

L1 — Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura

L2 — Added regression fixtures against the exact audited commit 89523ae8205dcc4aa834c3f62faf0ff6afda875e. The original implementation failed the new cases; the correction keeps public APIs, package versions and existing cancellation behavior outside the affected boundaries unchanged. No benchmarks, tags or publication.
