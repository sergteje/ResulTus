# Q05 — Targeted benchmark fixtures (#330)

Objective: extend the existing BenchmarkDotNet harness to cover recently delivered fallible mapping, traversal, nested validation context and workflow composition/observation. Branch: quality/wave4-330-benchmarks. Delivery: independent benchmark-only PR with explicit unmeasured rows; actual measurement is gated on separate owner approval. Test runner: Release build, CI; each benchmark's GlobalSetup checks correctness before measurement.

## Specs

- S1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- S2 — "BenchmarkDotNet Rendimiento Ampliar escenarios existentes"

## Tasks

| Task | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1: Map prior scenarios and implement fallible mapper equivalent manual comparison | S1,S2 | benchmark fixtures | in progress | pending |
| T2: Add full-report collect, bounded parallel and batched traversal | S1,S2 | benchmark fixtures | pending | pending |
| T3: Add child-validation context and workflow observation/composition scenarios | S1,S2 | benchmark fixtures | pending | pending |
| T4: Record explicit unmeasured rows, reproducible filters and limitations; compile | S1,S2 | documentation/build | pending | pending |

## Log

- L1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- L2 — baseline `25b8d7d`, issue #330. Existing `MapperBenchmark.Update_ResulTus` and `Update_HandWritten` already compare destination mutation and check property equality in setup; do not duplicate them. Fallible mapping (#284), nested fluent context (#293), workflow observations (#287) and the existing Collections traversal APIs are the next bounded targets. Do not execute BenchmarkDotNet or invent measurements.

- L3 — Added a dedicated CI workflow running every new fixture setup, without starting BenchmarkDotNet or collecting measurements. Fixture correctness and build remain pending CI.
