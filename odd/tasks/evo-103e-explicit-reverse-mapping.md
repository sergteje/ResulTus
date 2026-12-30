# EVO-103e — Explicit reverse mapping decision (#340)

Objective: establish the existing explicit two-method reverse mapping pattern, verify its limits, and avoid an API that promises an inverse without evidence.
Branch: `docs/evo-103e-explicit-reverse-mapping-integrated`
Delivery: one test/documentation-only PR; no product/API/version/dependency changes.
Test runner: Release Mapper tests across net8–11, packed compiler consumer and supported Native AOT/trimming, full existing CI.

## Specs

- S1 — "Define explicit declaration for reverse direction, reuse only demonstrably symmetric direct member mapping with opt-in; require explicit reverse mapping/converter for flattening ambiguity, string/enum many-to-one, conditional transformations and omitted information."
- S2 — "Demonstrate value versus manually declaring two existing mappings; if no meaningful improvement, document decision rather than add API."
- S3 — "Round-trip on supported bijection, explicit reverse converter, lossy/ambiguous mapping diagnostic, excluded member and null policy tests."
- S4 — "Forward behavior, evaluation order and existing generated signatures unchanged; old mappers compile."
- S5 — "Packed compiler consumer and AOT; docs list conditions where round-trip is not promised."
- S6 — "No automatic inversion, reflection, ORM or tracking, no atomic fallible update added here."

## Tasks

| Task | Specs | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2,S6 | Document decision and explicit two-method pattern | Complete | 35ec80fd642d329cecba4f3db5565e1ab1e00bce |
| T2 | S3,S4 | Add focused generated mapping tests without product edits | Complete | 8c53356315f0a0c9318e26708aae38cfdc15e51c |
| T3 | S5 | Add packed consumer and AOT witness after shared fixture owner integrates | Complete | bd62ec7dacf3c8cbfb621250844ffa0da4aaa7df |
| T4 | S3,S4,S5 | Full existing Release verification; record evidence | Complete | 64d122b82d8f3253daef4470e0287976b208f4ad |

## Log

- L1 — Owner's original issue #340: "Define explicit declaration for reverse direction, reuse only demonstrably symmetric direct member mapping with opt-in; require explicit reverse mapping/converter for flattening ambiguity, string/enum many-to-one, conditional transformations and omitted information. Produce a distinct generated method and plan; never infer semantic inverse of arbitrary converter. Enforce nullability, constructors, required/init fields, duplicate mapping, update vs creation constraints and clear diagnostics. Demonstrate value versus manually declaring two existing mappings; if no meaningful improvement, document decision rather than add API."
- L2 — Existing `MapperConfigurationTests.MapProperty_ShouldMapRenamedMembersInBothDirections` already verifies independently declared forward and reverse methods, rename and constructor target. Existing strict-source diagnostics detect unmapped roots, not arbitrary conversion loss. Reuse the current declarations, do not introduce inversion machinery. The mapper cannot prove the inverse of an arbitrary converter, including with strict source/target coverage. Tests will show a specific bijection, explicit loss decisions and existing diagnostics only.
- L3 — Initial base 299878753a49c8fd5ae5e9f087f1b3fe8445d780. Shared guide, packed and AOT fixtures are staged only after #337 integration; no generator or runtime files will be edited.

- L4 — Replayed the ODD and independent test draft on the verified #337 integration 58175642efb648d7c199c166e24bd8e873088ef9; preserve existing shared witnesses.

- L5 — Exact candidate `bd62ec7dacf3c8cbfb621250844ffa0da4aaa7df` (five paths, +250/-0; no product/API/dependency/version edits). The proof commit `64d122b82d8f3253daef4470e0287976b208f4ad` adds only a temporary reusable CI caller on a separate proof branch. [Run 52685036453](https://github.com/sergteje/ResulTus/actions/runs/52685036453) passed all 12 jobs. Raw build/test job 163048010523: 9,501 passed, zero failed/skipped; 84 assembly/TFM combinations, 173 Mapper tests per net8–11 (five new cases per TFM), 0 warnings/errors, Mapper runtime line coverage 100% (40/40), 25 valid skills. Coverage artifact 18214535825, SHA-256 `cb2012a273ca6e81274f639ef274c6f759aece9109f5e036eba991bde3eb1891`. Isolated packed consumer job 163048010831 restored only Mapper 1.4.0 and Mapper.SourceGenerators 1.4.0 from the candidate feed, built and executed the explicit reverse witness; packed feed artifact 18214037091, SHA-256 `c2bb127ae2c4df104b14056ac3f414eda93d799e172c270d371451047fe75441`. All assertions passed in Windows trimmed and Native AOT job 163048010781 and Linux Native AOT job 163048010863. All seven compiler-package matrix jobs succeeded. No published version changed. No performance claim: no runtime code was modified. Mixed old-public-baseline verification is applicable to the ordinary PR because an isolated consumer path changed; await its actual result before integration.
