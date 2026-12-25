# Preserve partial interface containers

- Objective — resolve #206
- Branch — audit5/interface-factory-containers
- Delivery — independent PR
- Runner — xUnit, Release, net8.0 through net11.0

## Specs

S1 — “Habré issue y pr. Además dime cómo seguirías con la evolución funcional del repo”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | Render interfaces in both source emitters | Implemented | This PR |
| T2 | S1 | Compile both variants in the generator harness | CI pending | This PR |

## Log

L1 — Habré issue y pr. Además dime cómo seguirías con la evolución funcional del repo

L2 — The fifth audit identified the case and the owner requested an issue and PR. Keep the change bounded; SDK validation is required in CI because the local environment has no .NET SDK.
