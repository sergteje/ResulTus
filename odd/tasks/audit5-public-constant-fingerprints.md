# Snapshot non-enum literal values

- Objective — resolve #207
- Branch — audit5/public-constant-fingerprints
- Delivery — independent PR
- Runner — xUnit, Release, net8.0 through net11.0

## Specs

S1 — “Habré issue y pr. Además dime cómo seguirías con la evolución funcional del repo”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | Render public CLR literal values invariantly | Implemented | This PR |
| T2 | S1 | Test changed and escaped values; verify snapshots | CI pending | This PR |

## Log

L1 — Habré issue y pr. Además dime cómo seguirías con la evolución funcional del repo

L2 — The fifth audit identified the case and the owner requested an issue and PR. Keep the change bounded; SDK validation is required in CI because the local environment has no .NET SDK.
