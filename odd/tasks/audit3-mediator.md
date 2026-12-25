# fix(mediator): prioritize derived messages and diagnose ambiguous handlers

Objective — Compute specificity at generation time, keeping the runtime dispatch path unchanged. Diagnose duplicate stream handlers and unsupported multiple interfaces of the same kind rather than discarding handlers.

Branch — audit3/mediator  
Delivery — one PR for the related findings  
Runner — xUnit v3 in Release, net8.0 through net11.0

## Specs

S1 — “Pues crea issues PRs etcétera”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| A2 | S1 | #137 Dispatch derived messages to the most specific handler | Implemented | This PR |
| A8 | S1 | #143 Diagnose duplicate stream handlers instead of selecting the first | Implemented | This PR |
| A9 | S1 | #144 Prevent silent loss of multiple handler interfaces on one class | Implemented | This PR |

## Log

L1 — Pues crea issues PRs etcétera

L2 — Compute specificity at generation time, keeping the runtime dispatch path unchanged. Diagnose duplicate stream handlers and unsupported multiple interfaces of the same kind rather than discarding handlers.
