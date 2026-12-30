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
| T1 | S1,S2,S6 | Document decision and explicit two-method pattern | In progress | — |
| T2 | S3,S4 | Add focused generated mapping tests without product edits | Pending | — |
| T3 | S5 | Add packed consumer and AOT witness after shared fixture owner integrates | Pending | — |
| T4 | S3,S4,S5 | Full existing Release verification; record evidence | Pending | — |

## Log

- L1 — Owner's original issue #340: "Define explicit declaration for reverse direction, reuse only demonstrably symmetric direct member mapping with opt-in; require explicit reverse mapping/converter for flattening ambiguity, string/enum many-to-one, conditional transformations and omitted information. Produce a distinct generated method and plan; never infer semantic inverse of arbitrary converter. Enforce nullability, constructors, required/init fields, duplicate mapping, update vs creation constraints and clear diagnostics. Demonstrate value versus manually declaring two existing mappings; if no meaningful improvement, document decision rather than add API."
- L2 — Existing `MapperConfigurationTests.MapProperty_ShouldMapRenamedMembersInBothDirections` already verifies independently declared forward and reverse methods, rename and constructor target. Existing strict-source diagnostics detect unmapped roots, not arbitrary conversion loss. Reuse the current declarations, do not introduce inversion machinery. The mapper cannot prove the inverse of an arbitrary converter, including with strict source/target coverage. Tests will show a specific bijection, explicit loss decisions and existing diagnostics only.
- L3 — Initial base 299878753a49c8fd5ae5e9f087f1b3fe8445d780. Shared guide, packed and AOT fixtures are staged only after #337 integration; no generator or runtime files will be edited.

- L4 — Replayed the ODD and independent test draft on the verified #337 integration 58175642efb648d7c199c166e24bd8e873088ef9; preserve existing shared witnesses.
