# Mutation pilot (#329)

Objective: establish a bounded Stryker.NET baseline and raw, reproducible mutation evidence.
Branch: quality/stryker-pilot. Strategy: one isolated Core Error pilot, manual/path-triggered
workflow, then measured expansion; no runtime package changes. Test runner: Stryker 5.2.0
VSTest net10.0 Release, existing .NET 11 Release CI.

## Specs

- S1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- S2 — Mutation testing supplements, never replaces the existing coverage gate; pilot scope explicit, evidence immutable per run, no arbitrary global threshold or silent exclusion.
- S3 — Use an isolated test-only pinned tool, prove a real tested mutant is killed, preserve tracked source and existing product package dependencies.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Verify tool package/runtime and configuration | S1,S3 | Official package/docs | Done | working branch |
| T2: Bounded Error pilot, artifact and provenance tooling | S1–S3 | Local script, workflow | Implemented; verification pending | working branch |
| T3: Execute pilot and record status/triage, full CI | S2,S3 | Local + Actions | Pending | — |
| T4: Expand per-package scope after pilot evidence | S2 | Follow-up measured increments | Pending | — |

## Log

- L1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- L2 — #329 scope. NuGet flat-container index and package archive verified dotnet-stryker 5.2.0, net10.0 tool entry point; docs confirm explicit TFM, VSTest, reporters, bounded concurrency and threshold configuration. Separate local manifest avoids shared tool updates. Pilot starts with Error.cs, not all Core; no score claimed before execution.
- L3 — Owner authorized autonomous PR, CI, merge and closure for verified quality issues. No new public NuGets for these tooling changes.
- L4 — Actions run 52479527390: 118 tests discovered, 206 generated mutants, coverage capture failed, zero killed; evidence assertion correctly failed. Retrying with coverage-analysis off and TargetFrameworks=net10.0; no valid mutation baseline yet.
- L5 — Actions run 52479872925 rejected build-properties: the pinned Stryker 5.2.0 does not support that key. Removed it; only the documented, recognized coverage-analysis option changes the retry.
- L6 — Actions run 52480065473 completed with coverage-analysis off, 10 selected mutants surviving, zero killed. Guard rejected the run; raw reports preserved. Trying a disposable tracked copy with single-target net10.0 project definitions and diagnostic logging; no production project or source changed.

- L7 — Single-target isolation still yielded zero killed. Stryker upstream issue #3588 reports the same xUnit v3/VSTest symptom. Test a disposable xUnit 2.9.3 VSTest clone, restricted to the unchanged ErrorTests.cs, with explicit provenance and existing killed-mutant guard. This is diagnostic only; CI evidence remains required.
