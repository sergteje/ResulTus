# Wave 4 — scoped fallible mapping measurement (#330)

Objective: obtain repeated, bounded fallible mapper BenchmarkDotNet results on one host. Branch: quality/wave4-330-benchmark-measurement. Delivery: scoped measurement workflow and reports, no public package release. Runner: BenchmarkDotNet DefaultJob, .NET 10 target, SDK 11, Release.

## Specs

- S1 — "Sigue"
- S2 — Repeated measurements of existing new rows, on one machine and SDK, with actual artifacts and limitations documented; no unfiltered benchmark suite.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Add controlled same-host filtered runs | S1,S2 | CI workflow | Done | #361 |
| T2: Check setup and capture two reports and environment | S1,S2 | CI artifact | Done | #361 |
| T3: Record results, variance, caveats and reproduction | S1,S2 | docs/performance.md | Done | #361 |
| T4: Other new benchmark areas | S1,S2 | follow-up filtered runs | Pending | — |

## Log

- L1 — "Sigue"
- L2 — Prior PR #359 added the scenarios and verified their setup. This task measures only FallibleMapperBenchmark first, including its equivalent manual comparison and success/early/late failure parameters; other scenarios remain unmeasured.
- L3 — The available execution container has no .NET SDK; the isolated GitHub-hosted runner carries unavoidable shared-host noise. The two sequential DefaultJob runs capture environment and full reports; observations do not establish dedicated-hardware performance or cross-machine comparisons.

- L4 — PR #361 merged as `47739f13cc5eef54633401069e02259501ebd05d`. Actions run 52539684878 ran the six filtered scenarios twice on the same host, verified both report inventories and retained the reports and environment as artifact 18152458964 (30-day retention). `docs/performance.md` records both observations, the shared-host and priority limitations and reproduction command. Full CI passed. T4 remains pending across the other benchmark areas.
