# EVO-506c — ASP.NET Core pagination

Objective: Add thin offset and cursor response DTOs for already-selected rows, preserving caller-supplied metadata and never counting, querying or enumerating the supplied collection.
Branch: feat/evo-506c-aspnetcore-pagination
Issue: #234
Delivery: Independent PR, standard verification and release after approval.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved feature from EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency, queries, implicit count or provider integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented; CI pending | — |
| T2 | S1,S3 | documentation, API gate and tests | Implemented; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base ceee789fbc3bc371bf79146db254961e36341ff5; issue #234.
- L3: Public API snapshot and package README do not expose pagination. Add separate sealed generic response DTOs: PagedResponse<T> (one-based page, positive size, nullable nonnegative total), CursorPageResponse<T> (positive size and explicitly supplied next cursor, null ends pagination). Both retain the supplied IReadOnlyList<T> reference and do not read Count or enumerate it; caller owns consistency and mutation. No pagination execution or implicit count, no result adapter changes.
- L4: Wrote tests before DTO implementation. Added argument boundaries, known/unknown total, empty page, opaque/terminal cursor, a list whose Count/indexer/enumerator throw, existing MVC and Minimal API success/failure adapters, and source-generated JSON roundtrips. The isolated packed consumer uses both DTOs and generated JSON metadata.
- L5: New public API snapshot candidate matches the existing reflection renderer (generic type names, constructor default arguments, declaration-order properties). Package README, skill and changelog updated. No SDK executable in the environment, so solution/tests, actual snapshot generation/check, snippet/skill gates and packed-consumer execution remain CI requirements; no AOT execution or performance claimed.
