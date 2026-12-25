# Validate union container shapes and identifiers

Objective — Generate valid escaped identifiers and diagnose containers that cannot be constructed.

Branch — audit4/union  
Delivery — one PR closing #178  
Runner — xUnit v3 Release, net8.0 through net11.0

## Specs

S1 — “Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| R13 | S1 | #178 Fix escaped identifiers and reject unsupported constructors/abstract containers with RESULTUNION002 | Implemented | This PR |

## Log

L1 — Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura

L2 — Regression tests reproduced a generator crash on escaped names and missing diagnostics on abstract and primary-constructor containers. Preserve escaped source identifiers, use semantic names for safe hint names, and reject shapes whose generated private constructor or factory cannot instantiate the type.

L3 — Additional contextual-keyword probes found that a qualified name may be legal while the corresponding declaration/constructor is not (required). Explicitly escape contextual identifiers and verify nine such names.
