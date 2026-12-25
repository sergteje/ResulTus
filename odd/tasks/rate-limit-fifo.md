# Guarantee progress for queued rate-limit callers

- Objective — resolve #108
- Branch — fix/rate-limit-fifo-108
- Delivery — one pull request for this issue
- Runner — xUnit v3, Release, net8.0 through net11.0

## Specs

S1 — “Dale comienza con esas 2” — Guarantee progress for queued rate-limit callers (#108).

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | Single-wake regression | Implemented | fe3eaa0 |
| T2 | S1 | Regression coverage and documentation | Implemented | This commit |

## Log

L1 — Dale comienza con esas 2

L2 — [Test-only run](https://github.com/sergteje/ResulTus/actions/runs/51737585312/job/159940731747) isolates one timer at the boundary. Keep queue positions stable across windows. Only the head schedules a delay and its successor rechecks capacity after admission or cancellation.
