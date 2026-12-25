# Document the evolution roadmap for existing packages

- Objective — publish the implementation roadmap for the existing 25 packages
- Branch — docs/functional-evolution-roadmap
- Delivery — documentation-only PR
- Runner — Markdown reference and backlog consistency checks; repository CI

## Specs

S1 — “Crea esta hoja de ruta de evolución como un .md sé muy preciso en lo que hay que hacer como hacerlo y conseguirlo implementar. Puedes subir el md al repo, por que será nuestra hora de ruta de las tareas futuras que iremos implementando”

S2 — “A eso EF No nada relacionado con entity framework, lo odio”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | Document phases, stable task IDs, all 25 packages, acceptance tests, release gates and consumer scenarios | Implemented | This PR |
| T2 | S2 | Keep mapping and validation independent of data access libraries; remove all references and provider-specific tests from the roadmap | Implemented | This PR |
| T3 | S1 | Link the roadmap from ECOSYSTEM.md and validate Markdown references | Implemented | This PR |

## Log

L1 — Crea esta hoja de ruta de evolución como un .md sé muy preciso en lo que hay que hacer como hacerlo y conseguirlo implementar. Puedes subir el md al repo, por que será nuestra hora de ruta de las tareas futuras que iremos implementando

L2 — A eso EF No nada relacionado con entity framework, lo odio

L3 — The roadmap is a living proposal, not authorization to implement the backlog. No runtime, package or release changes. Verified all 38 task anchors and package coverage, relative file references against the base tree, and the absence of the excluded framework in EVOLUTION.md. No .NET SDK locally; GitHub CI remains the repository gate.
