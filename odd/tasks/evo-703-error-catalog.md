# EVO-703 — Opt-in scoped error metadata catalog (#343)

Objective: expose deterministic safe compile-time error metadata, independent of Core.
Branch: proof/evo-703-error-catalog (isolated proof); ordinary branch subject to owner approval.
Delivery: specification first, independent generator change, full ordinary and packed proof before PR.
Test runner: existing xUnit generator tests, SDK/TFM matrix and packed consumer, Native AOT/trimmed smoke.

## Specs

- S1 — Owner's selected contract: “Sí, catálogo opt-in”.
- S2 — Issue #343: “Emit immutable deterministic metadata (code, ErrorType, safe template identifier/parameter metadata only as explicitly declared), lookup by code within explicit scope, no global uniqueness assumption.”
- S3 — Issue #343: “Detect duplicate/conflicting code within scope without altering existing diagnostics or silently merging unrelated factories.”
- S4 — Issue #343: “Preserve generic/nested constraints, stable hint names, incremental equality and older factory APIs.”
- S5 — Issue #343: “Separate safe documentation metadata from actual instance details; no real parameter values or sensitive raw templates by default.”
- S6 — Issue #343: “Consumer can access without reflection or invoking factory; AOT and compiler-host matrix, no secrets in catalog fixtures.”
- S7 — Issue #343: “No global registry/scanning, new public NuGet or implicit localization engine. Core remains independent.”

## Tasks

| Task | Specs | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1–S7 | Freeze API and generator-only surface | Specified | — |
| T2 | S1–S5 | Optional generated marker, scoped metadata and diagnostics | Isolated proof passed | d0bdb0c7 |
| T3 | S2–S6 | Compile/runtime, collision, stability and legacy output tests | Isolated proof passed | d0bdb0c7 |
| T4 | S4,S6,S7 | Isolated packed old Core, supported compiler/TFMs, AOT/trimmed proof | Isolated proof passed | d0bdb0c7 |
| T5 | S1–S7 | Package README, skill, changelog, diagnostics and ordinary CI | Isolated proof passed; integrated CI pending | d0bdb0c7 |

## Log

- L1 — Owner: “Sí, catálogo opt-in”.
- L2 — Frozen additive API: internal generated `ResulTus.SourceGenerators.GenerateErrorCatalogAttribute`, applied together with `[ResultErrors]`. Nested fixed-name `ErrorCatalog` contains immutable `ErrorMetadata` exposing Code and Type, read-only Entries ordered by ordinal code, TryGet ordinal lookup with false for missing/null. Scope is the individual opted-in factory type. Same-code/same-category overloads deduplicate; differing category in the same code and generated member collisions are diagnosed only within opt-in. No templates, parameter metadata, or values in this catalog version. Existing factories/constants and Core remain unchanged. No new runtime or dependency, release, migration, production or other project edits.
- L3 — Exact read-only base f4fc3c23f14a9cd765e96e1fb27c0515e7d3b836; existing extraction and constants behavior reviewed. Existing compiler compatibility is SDK 11 with targets net8–11; unsupported stock older SDK compilers remain unsupported. Proof branch is isolated, no ordinary PR until independently verified and coordinated.

- L4 — ODD committed before product edits at a4298b65d1d22975eaedeb6d3e7eb3d791ff9f34. The legacy extraction path and candidate equality are preserved; catalog generation is separate. The existing packed isolated consumer now uses the catalog; the temporary standalone proof additionally checks old published Core. No shared compiler/AOT sample edits.

- L5 — Exact isolated proof d0bdb0c74792cfcf704c006bec3a057ef117ee1b: [run 52671719709](https://github.com/sergteje/ResulTus/actions/runs/52671719709), 16/16 jobs passed; build 0 warnings/errors, SourceGenerators 70/70 on each target net8–11, ordinary tests 9,373 passed, 0 failed/skipped. Coverage gate ≥90% each package, 42 documents and 254 snippets compiled, DocFX 0 warnings/errors. Packed isolated consumers 25/25, compiler cases 7/7 (four SDK11 targets and three expected unsupported stock compiler cases). Separate jobs packed the candidate against published Core 1.9.0, exact two-package graphs and live consumer passed net8–11; net10 trimmed and Linux Native AOT publish/run both passed. [Packed feed artifact 18207318855](https://github.com/sergteje/ResulTus/actions/runs/52671719709/artifacts/18207318855). No package published; temporary proof workflow retained on proof branch only.

- L6 — Ordinary overlay prepared on exact main aca0881a81f6085d718c70b08d7c00a74731e95b after the independent Workflow and Resilience work. All ten intended original path states match the isolated proof base, including three absent new paths; no project/dependency/SDK/Core graph changes. Nine product/test/documentation blobs are exactly the accepted proof bytes; this ODD log adds integrated provenance. The temporary workflow is excluded. Ordinary integrated CI is still required; isolated results are historical, not claimed as a run on this main.
