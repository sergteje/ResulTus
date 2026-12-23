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

**S1 - Benchmark-only dependencies.** Add central package versions for Mapster 10.0.16 and
AutoMapper 13.0.1 (both MIT; AutoMapper 13 is the stable pre-commercial line consistent with the
MediatR 12.5.0 pin) and reference them plus `ResulTus.Mapper` and
`ResulTus.Mapper.SourceGenerators` (analyzer) only from `tests/ResulTus.Benchmarks`. Shipped
packages gain no dependency.

**S2 - Representative shapes.** `MapperBenchmark` covers flat DTO mapping, nested object + list
mapping, convention flattening (`Customer.Name` → `CustomerName`, `Customer.Address.City` →
`CustomerAddressCity`) and dictionary value mapping (`Dictionary<string, LineSource>` →
`Dictionary<string, LineDto>`). Each shape compares ResulTus.Mapper generated mapping, Mapster,
AutoMapper and a hand-written method with equivalent semantics; AutoMapper maps are configured
once in setup and Mapster is warmed/compiled in setup. Sinks and returned checksums keep mapped
objects observable so allocations cannot be eliminated.

**S3 - Measurement and recording.** Run the Mapper benchmark rows on this machine in Release with
BenchmarkDotNet `DefaultJob` and `MemoryDiagnoser`; record machine, SDK/runtime, job, row meanings
and a descriptive readout in `docs/performance.md` (per the noise-floor and fair-comparison rules;
a single run is descriptive unless repeated). If AutoMapper cannot map a shape fairly without
custom code, record that limitation and compare only the implementations supporting the shape.
Add the Mapper area to `docs/performance.md` current standing/known gaps where appropriate; update
root/package changelogs and READMEs with the measured result.

**S4 - Verification.** Benchmark project builds under Release with all solution tests green;
ApiCompat snapshots unchanged; SnippetGate and DocFX green; `docs/performance.md` contains the
new measured section and reproduction filter.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2 | inline | pending | |
| T2 | S3 | inline | pending | |
| T3 | S3, S4 | inline | pending | |

## Log

**L1 - Owner request (2026-12-23).** "Arranca" — start M2: measured Mapper benchmarks against
Mapster/AutoMapper/hand-written before the 1.0 closure.
