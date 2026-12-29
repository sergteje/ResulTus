# Q01 — Meziantou analyzer pilot (#326)

Objective: add a private, independently versioned static-analysis dependency to a small multi-target runtime project, prove a real analyzer diagnostic and package isolation, then use measured evidence for a later expansion. Branch: `chore/wave4-326-meziantou`. Delivery: independent tooling PR, no version/tag/release change. Test runner: .NET SDK 11 Release build/pack, temporary negative compiler fixture, packed consumer CI and existing analyzer/compiler gates.

## Specs

- S1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- S2 — "Meziantou.Analyzer Análisis estático Incorporar progresivamente"
- S3 — "Sin tocar arquitectura ya lo haré yo o dot"
- S4 — Issue #326: pilot first; pin a compatible version centrally; private analyzer-only assets; preserve existing rules and warnings-as-errors; prove the analyzer runs, verify no published dependency, document scope and build overhead.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Verify upstream package/license, choose small pilot | S1,S2,S4 | Metadata and source inspection | Done | — |
| T2: Integrate centrally pinned analyzer into one project and scope explicit rule priorities | S2,S4 | Tooling configuration | Done | — |
| T3: Prove expected analyzer diagnostic and package isolation | S2,S4 | Entry-point script, isolated temporary fixture, CI | Done | — |
| T4: Record pilot validation, measurements, limitations and expansion policy | S1–S4 | Release CI + documentation | Done (local pilot; CI pending) | — |

## Log

- L1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- L2 — Base `25b8d7d`; read AGENTS.md and #326. No Engram task mirror is tracked under odd/. The NuGet flat-container index returned stable 3.0.366. Its exact package archive passed CRC; nuspec specifies MIT, developmentDependency=true and no framework dependencies. It carries Roslyn 5.0/5.6/5.9 analyzer assemblies, not runtime libraries, and upstream source commit `19338df4e186bf15021dbf26a83caf65904f0f81`. The repository compiles with SDK 11/Roslyn 5.12; the pilot does not attach analyzers to compiler-consumer projects on older SDKs.

- L3 — Opted in only the Mapper package; all four target frameworks compiled in Release with 0 warnings and 0 errors. Pack succeeded with the existing version 1.4.0. The expected-error fixture reported MA0001 (implicit `Equals`), the corrected fixture built, and a fresh isolated consumer resolved the exact candidate from the local feed with no Meziantou dependency; consumer compile/run and nupkg inspection both passed. The script runs in the existing CI packed-consumers job.
- L4 — Three `net11.0` warm rebuilds using identical commands on the shared Linux host measured medians 6.744 s before and 6.789 s after. This is an observation within run-to-run variation, not a whole-solution build budget. See `docs/static-analysis.md` for the six samples, environment, verification steps and expansion policy. No runtime, public API or version changes.
- L5 — Full CI, API, coverage, DocFX, AOT and consumer matrices require the hosted workflow. A local Mapper test matrix initially hit a missing older-SDK apphost pack (MSB3030); the matching official 8/9/10 apphost packs were subsequently installed and verified against NuGet.org catalog SHA512. The local matrix is being rerun; it is not counted as passed here. No BenchmarkDotNet execution was requested.
