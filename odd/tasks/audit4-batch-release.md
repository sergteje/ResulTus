# Introduce explicit batch publishing

- Objective — resolve #182
- Branch — audit4/batch-release
- Delivery — independent tooling/CI PR, no actual release
- Runner — .NET Release verifier self-test and workflow validation

## Specs

S1 — “Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | Explicit main-commit manifest and verified-feed staging | Implemented | This PR |
| T2 | S1 | Separate ordered OIDC uploads, public proof, mirror and exact tag finalization | Implemented | This PR |
| T3 | S1 | Offline fixtures, validation and recovery documentation | Implemented | This PR |

## Log

L1 — Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura

L2 — A newly introduced manifest on main authorizes exact versions in reviewed dependency order. Existing package-tag publishing remains available. The C# tool stages verified candidate bytes and tests the plan offline; credentials, tags, releases and live NuGet upload are not exercised by test fixtures. Live OIDC policy is verified only on a real authorized release.
