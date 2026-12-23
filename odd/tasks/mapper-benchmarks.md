# ResulTus.Mapper benchmarks

**Objective.** Add measured BenchmarkDotNet coverage for `ResulTus.Mapper` generated mapping against
Mapster, AutoMapper and hand-written code on representative shapes (flat, nested+collection,
flattening and dictionaries), so 1.0 claims are based on reproducible numbers rather than prose.
Mapster and AutoMapper are benchmark-only references; the shipped Mapper packages gain no
dependency.
**Branch.** `feat/mapper-benchmarks` (stacked on the Mapper slices)
**Delivery.** Benchmark project and `docs/performance.md` section; release remains owner-approved.
**Test runner.** `dotnet test ResulTus.slnx -c Release`; benchmark run:
`dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter "*MapperBenchmark*"`.

## Specs

**S1 - Benchmark-only dependencies.** Add a central package version for Mapster 10.0.16 (MIT) and
reference it plus `ResulTus.Mapper` and `ResulTus.Mapper.SourceGenerators` (analyzer) only from
`tests/ResulTus.Benchmarks`. AutoMapper is omitted: every MIT line is below 15.1.4 and carries
unresolved high-severity NuGet advisories, while 15.1.4+ is RPL-1.5/commercial. Shipped packages
gain no dependency.

**S2 - Representative shapes.** `MapperBenchmark` covers flat DTO mapping, nested object + list
mapping, convention flattening (`Customer.Name` → `CustomerName`, `Customer.Address.City` →
`CustomerAddressCity`) and dictionary value mapping (`Dictionary<string, LineSource>` →
`Dictionary<string, LineDto>`). Each shape compares ResulTus.Mapper generated mapping, Mapster and
a hand-written method with equivalent semantics; Mapster is warmed/compiled in setup. Sinks and
returned checksums keep mapped objects observable so allocations cannot be eliminated and setup
validates that every implementation maps the same values.

**S3 - Measurement and recording.** Run the Mapper benchmark rows on this machine in Release with
BenchmarkDotNet `DefaultJob` and `MemoryDiagnoser`; the measured runs (two passes) record machine,
SDK/runtime, job, row meanings and a descriptive readout in `docs/performance.md` (per the
noise-floor and fair-comparison rules). Add the Mapper area to `docs/performance.md` current
standing/known gaps; update root/package changelogs and READMEs with the measured result.

**S4 - Verification.** Benchmark project builds under Release with all solution tests green;
ApiCompat snapshots unchanged; SnippetGate and DocFX green; `docs/performance.md` contains the
new measured section and reproduction filter.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2 | inline | done | c1dfe08 |
| T2 | S3 | inline | done | c1dfe08 |
| T3 | S3, S4 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-23).** "Arranca" — start M2: measured Mapper benchmarks against
Mapster/AutoMapper/hand-written before the 1.0 closure.

**L2 - AutoMapper decision and measurement evidence (2026-12-23).** AutoMapper was omitted from
the comparison: every MIT release line is below 15.1.4 and triggers unresolved high-severity NuGet
advisories (NU1903), while the patched 15.1.4+ line is RPL-1.5/commercial, the same boundary that
keeps MediatR pinned at 12.5.0. Mapster 10.0.16 (MIT) is referenced only by the benchmark project.
`MapperBenchmark` ran twice on Intel Core i7-6700 / Windows 10 22H2 / .NET SDK 11.0.101 / runtime
10.0.16, BenchmarkDotNet 0.15.8 DefaultJob + MemoryDiagnoser: Run 1 / Run 2 means — Flat ResulTus
9.36/11.50 ns vs Mapster 18.96/18.91 ns vs hand 10.65/10.71 ns; Order 72.83/73.47 vs 96.49/92.90 vs
69.68/69.84; Flatten 10.86/10.52 vs 20.04/20.04 vs 10.00/9.82; Dictionary 105.62/105.83 vs
270.16/261.98 vs 102.46/101.86, with allocations equal to hand-written on every row and Mapster
+192 B on dictionaries (648 B vs 456 B). Release build 0 warnings/0 errors; full solution tests
green (exit 0); SnippetGate 42 documents/241 blocks; DocFX 0 warnings/0 errors; ApiCompat snapshots
unchanged.
