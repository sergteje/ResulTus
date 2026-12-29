# Collections traversal benchmark (#330)

Objective: measure sequential, bounded parallel and batched traversal on two input sizes and success/failure states. Branch: quality/wave4-330-collections-measurement. Delivery: scoped same-host DefaultJob reports; no package release. Runner: .NET 10, Release.

## Specs

- S1 — "Sigue"
- S2 — Measure only the affected benchmark, repeat on the same host and preserve report evidence.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Measure 12 traversal combinations twice | S1,S2 | CI | Done | this change |
| T2: Verify reports and behavior equivalence | S1,S2 | CI artifacts and GlobalSetup | Done | this change |
| T3: Document results and runner limitations | S1,S2 | docs | Done | this change |

## Log

- L1 — "Sigue"
- L2 — #330: independently measure TraversalReportBenchmark on a shared GitHub-hosted runner; GlobalSetup verifies output, order and checksums. Compare only two sequential runs on that runner and SDK.

- L3 — Actions run 52543117090: both sequential passes completed and their CSV inventories verified; environment and reports retained as artifact 18153698322. The shared runner did not permit high-priority scheduling. Actual observations and reproduction are documented in docs/benchmarks-collections-2026-12-29.md; no cross-host comparison is implied. Other #330 scenarios remain pending.
