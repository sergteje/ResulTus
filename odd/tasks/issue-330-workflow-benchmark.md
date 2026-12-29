# Workflow composition benchmark (#330)

Objective: obtain repeatable observations of inline, composed and observed workflow execution. Branch: quality/wave4-330-workflow-measurement. Delivery: scoped same-host DefaultJob reports, no release. Test runner: .NET 10, Release.

## Specs

- S1 — "Sigue"
- S2 — Measure only the affected benchmark, repeat on the same host and preserve report evidence.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Measure workflow composition twice | S1,S2 | CI | Pending | — |
| T2: Verify nine cases and preserve reports | S1,S2 | CI artifacts | Pending | — |
| T3: Document results and runner limitations | S1,S2 | docs | Pending | — |

## Log

- L1 — "Sigue"
- L2 — #330: independently measure WorkflowCompositionBenchmark on a shared GitHub-hosted runner; compare only two sequential runs on that runner and SDK, do not claim differences below repeatability.
