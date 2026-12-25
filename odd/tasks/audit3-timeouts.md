# fix(resilience): preserve deadlines and bound initial hedge storage

Objective — Contain timer callback failures and check expiration before committing already completed tasks. Exercise typed and untyped deadlines with a manual clock, verify reuse and avoid preallocating unused hedge entries.

Branch — audit3/timeouts  
Delivery — one PR for the related findings  
Runner — xUnit v3 in Release, net8.0 through net11.0

## Specs

S1 — “Pues crea issues PRs etcétera”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| A3 | S1 | #138 Contain exceptions from timer-driven cancellation callbacks | Implemented | This PR |
| A4 | S1 | #139 Reject completed results returned after the attempt deadline | Implemented | This PR |
| A15 | S1 | #150 Avoid reserving the full hedge limit before starting work | Implemented | This PR |

## Log

L1 — Pues crea issues PRs etcétera

L2 — Contain timer callback failures and check expiration before committing already completed tasks. Exercise typed and untyped deadlines with a manual clock, verify reuse and avoid preallocating unused hedge entries.
