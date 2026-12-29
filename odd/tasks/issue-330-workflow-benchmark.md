# Workflow composition benchmark (#330)

Objective: obtain repeatable observations of inline, composed and observed workflow execution. Branch: quality/wave4-330-workflow-measurement. Delivery: scoped same-host DefaultJob reports, no release. Test runner: .NET 10, Release.

## Specs

- S1 — "Sigue"
- S2 — Measure only the affected benchmark, repeat on the same host and preserve report evidence.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Measure workflow composition twice | S1,S2 | CI | Done | this change |
| T2: Verify nine cases and preserve reports | S1,S2 | CI artifacts | Done | this change |
| T3: Document results and runner limitations | S1,S2 | docs | Done | this change |

## Log

- L1 — "Sigue"
- L2 — #330: independently measure WorkflowCompositionBenchmark on a shared GitHub-hosted runner; compare only two sequential runs on that runner and SDK, do not claim differences below repeatability.

- L3 — Actions run 52542965880: both sequential passes completed and their CSV inventories verified; environment and reports retained as artifact 18154676270. The shared runner did not permit high-priority scheduling. Actual observations and reproduction are documented in docs/benchmarks-workflow-2026-12-29.md; no cross-host comparison is implied. Other #330 scenarios remain pending.
