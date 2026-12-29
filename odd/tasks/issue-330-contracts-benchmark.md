# Contracts context benchmark (#330)

Objective: measure nested validation with and without context on success and early/late failure. Branch: quality/wave4-330-contracts-measurement. Delivery: read-only scoped workflow and retained artifacts; no package release. Runner: .NET 10, Release.

## Specs

- S1 — "Sigue macho sin pausa"
- S2 — Measure only the existing ContractContextBenchmark, two sequential runs on the same host, and preserve evidence without extrapolating across machines.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Measure six contract-context scenarios twice | S1,S2 | CI | Done | this change |
| T2: Verify reports and preserve raw evidence | S1,S2 | CI artifacts | Done | this change |
| T3: Document measured results and limitations | S1,S2 | docs | Done | this change |

## Log

- L1 — "Sigue macho sin pausa"
- L2 — #330: ContractContextBenchmark validates equivalent fixed and context rule outputs in GlobalSetup. Measure success, early failure and late failure with 16 lines using BenchmarkDotNet DefaultJob, two sequential runs on one GitHub-hosted shared runner. Measurements have not yet been run; results must be reviewed before any claims or issue closure.

- L3 — Actions run 52610474903 on the PR merge commit measured six cases twice. Both report inventories passed validation and artifact 18184175173 contains the two reports and environment. The full repository CI remains required.
- L4 — Results, reproduction command and limits are documented in docs/benchmarks-contracts-2026-12-29.md. The shared runner did not permit high-priority scheduling; no cross-machine conclusion is drawn.
