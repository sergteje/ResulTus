# Resilience cancellation and time-boundary hardening

- Objective — resolve #109, #110 and #111 together; the three issues touch the same retry, hedge and circuit paths.
- Branch — fix/resilience-audit-boundaries
- Delivery — one pull request with behavior, deterministic regressions and docs; no publication.
- Runner — xUnit v3, Release, net8.0 through net11.0.

## Specs

S1 — “Sigue con el resto de issues y pr que están en el chat de ResulTus” — Preserve the primary hedge outcome and observe pending copies when internal cleanup callbacks throw (#109).
S2 — “Sigue con el resto de issues y pr que están en el chat de ResulTus” — Validate timer duration bounds consistently, without unsafe wall-clock deadline arithmetic (#110).
S3 — “Sigue con el resto de issues y pr que están en el chat de ResulTus” — Treat caller cancellation before outcome commitment as cancellation, including half-open probes (#111).

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | Hedge cleanup, bounded diagnostic and deterministic regression | Implemented | This commit |
| T2 | S2 | Shared builder validation, elapsed windows and DI regression | Implemented | This commit |
| T3 | S3 | Post-await commitment check and half-open probe regression | Implemented | This commit |

## Log

L1 — Sigue con el resto de issues y pr que están en el chat de ResulTus

L2 — The focused regression fixture against main `4f36bc6` reproduced 17 failures of 22 cases on net11.0, with 0 build warnings/errors: throwing internal hedge callbacks replaced winning results/primary faults; invalid timer durations were accepted, large date arithmetic overflowed, and canceled non-cooperative ordinary probes committed results. No public API changes or release tag.

L3 — Post-fix net11.0 Release builds passed with zero warnings/errors and in-process xUnit results: Resilience 107/107, Resilience.DependencyInjection 15/15. The full CI runs all four frameworks and package gates. The local host has only net11.0 runtime, so the remaining framework execution is delegated to CI.
