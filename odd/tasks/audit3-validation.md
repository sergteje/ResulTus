# fix(validation): stop incomplete failures at contract boundaries

Objective — Reject invalid validation results with an explicit InvalidOperationException before calling the handler, aggregating child issues or exposing successful assertions. Guard default failures in MVC and minimal API adapters. Exercise synchronous and asynchronous bridges.

Branch — audit3/validation  
Delivery — one PR for the related findings  
Runner — xUnit v3 in Release, net8.0 through net11.0

## Specs

S1 — “Pues crea issues PRs etcétera”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| A1 | S1 | #136 Validation must never continue after a failed contract without details | Implemented | This PR |
| A5 | S1 | #140 Preserve incomplete validation failures across child validators and assertions | Implemented | This PR |
| A6 | S1 | #141 Handle missing validation details in MVC and minimal API adapters | Implemented | This PR |

## Log

L1 — Pues crea issues PRs etcétera

L2 — Reject invalid validation results with an explicit InvalidOperationException before calling the handler, aggregating child issues or exposing successful assertions. Guard default failures in MVC and minimal API adapters. Exercise synchronous and asynchronous bridges.
