# Wave 4 — Mapper Update measurement (#330)

Objective: measure the existing Mapper Update and equivalent hand-written baseline in isolation.
Branch: `quality/mapper-update-bench`. Delivery: scoped measurement workflow, followed by reviewed
results and a separate documentation update. Test runner: BenchmarkDotNet DefaultJob, .NET 10,
Release, two sequential runs on the same host, plus existing Release CI.

## Specs

- S1 — "BenchmarkDotNet Rendimiento Ampliar escenarios existentes"
- S2 — "Sigue macho sin pausa"
- S3 — Measure only the named existing-destination comparison; verify both outputs and preserve
  raw reports, inputs, runtime and hardware details. Do not claim performance before evidence.

## Tasks

| Task | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| Verify benchmark equivalence in existing setup | S1,S3 | MapperBenchmark.GlobalSetup | Done | — |
| Measure two passes and preserve evidence | S1,S3 | Dedicated workflow, .NET 10 | Done | — |
| Review results and document uncertainty | S2,S3 | Result review | Done | — |

## Log

- L1 — "Sigue macho sin pausa"
- L2 — Issue #330 calls for targeted measurements; MapperBenchmark already provides
  `Update_ResulTus` and `Update_HandWritten`, and GlobalSetup compares all mapped fields.
  Both methods are filtered in each pass; a shared host is descriptive rather than a
  dedicated performance baseline. No complete BenchmarkDotNet suite is run.
- L3 — GitHub Actions run 52612032719 executed both passes successfully, validated both requested CSV rows, and retained artifact 18183416415. `docs/benchmarks-mapper-update-2026-12-29.md` records observations, exact environment and shared-runner limitations. CI for the PR remains required.
