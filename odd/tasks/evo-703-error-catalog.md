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
| T2 | S1–S5 | Optional generated marker, scoped metadata and diagnostics | Candidate, proof pending | — |
| T3 | S2–S6 | Compile/runtime, collision, stability and legacy output tests | Candidate, proof pending | — |
| T4 | S4,S6,S7 | Isolated packed old Core, supported compiler/TFMs, AOT/trimmed proof | Pending | — |
| T5 | S1–S7 | Package README, skill, changelog, diagnostics and ordinary CI | Candidate, proof pending | — |

## Log

- L1 — Owner: “Sí, catálogo opt-in”.
- L2 — Frozen additive API: internal generated `ResulTus.SourceGenerators.GenerateErrorCatalogAttribute`, applied together with `[ResultErrors]`. Nested fixed-name `ErrorCatalog` contains immutable `ErrorMetadata` exposing Code and Type, read-only Entries ordered by ordinal code, TryGet ordinal lookup with false for missing/null. Scope is the individual opted-in factory type. Same-code/same-category overloads deduplicate; differing category in the same code and generated member collisions are diagnosed only within opt-in. No templates, parameter metadata, or values in this catalog version. Existing factories/constants and Core remain unchanged. No new runtime or dependency, release, migration, production or other project edits.
- L3 — Exact read-only base f4fc3c23f14a9cd765e96e1fb27c0515e7d3b836; existing extraction and constants behavior reviewed. Existing compiler compatibility is SDK 11 with targets net8–11; unsupported stock older SDK compilers remain unsupported. Proof branch is isolated, no ordinary PR until independently verified and coordinated.

- L4 — ODD committed before product edits at a4298b65d1d22975eaedeb6d3e7eb3d791ff9f34. The legacy extraction path and candidate equality are preserved; catalog generation is separate. The existing packed isolated consumer now uses the catalog; the temporary standalone proof additionally checks old published Core. No shared compiler/AOT sample edits.
