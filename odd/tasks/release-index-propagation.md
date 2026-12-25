# Stabilize the public restore during NuGet index propagation

Objective — Eliminate the transient NU1102 window after a proven public package download, without relaxing exact restore or altering release credentials, tags or versions.
Branch — ci/release-index-propagation
Delivery — separate PR for #162
Runner — `dotnet run --project scripts/ReleaseVerification -c Release -- self-test`, Release CI.

## Specs

S1 — "Pues sigue"

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | #162 exact target indexing retry | implemented | This PR |
| T2 | S1 | #162 offline scripted regressions and docs | locally verified | This PR |

## Log

L1 — Pues sigue

L2 — The Contracts.Mediator 1.1.1 publication in run 51779602684 returned Created, then verified the exact archive contents and commit, but restore reported NU1102 for 1.1.1. A read-only rerun after the public version index caught up passed. Retry only exact-target NU1102 diagnostics after archive proof; clear partial restore state each time. The existing consumer deadline bounds eight attempts with backoff and cancellation, and all other failures fail closed.

L3 — Local SDK 11.0.100 Release build zero warnings and errors; all verifier self-tests passed, including transient exact-target NU1102, clean caches and graph, persistent absence, unrelated/mixed errors and cancellation. No live publication, benchmark, tag action or package version change. Full Release CI remains the merge gate.
