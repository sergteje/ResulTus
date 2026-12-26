# EVO-103a — strict unmapped target policy

Objective: Opt-in explicit target coverage without changing legacy behavior.
Branch: feat/evo-103a-strict-target
Issue: #257
Delivery: independent PR, release coordinated separately.
Test runner: dotnet test tests/ResulTus.Mapper.Tests -c Release; solution CI.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement approved EVO-103a from EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No dependencies or ORM.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Isolated increment.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | attribute and generator | Implemented; CI pending | — |
| T2 | S1,S3 | tests, API snapshot, docs | Implemented; CI pending | — |
| T3 | S1,S3 | strict required-member constructor coverage | Implemented; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Issue #257 narrows this increment to strict target coverage. Existing missing targets already report RESULTMAP005. A same-name source exclusion was the intentional legacy exception; strict requires explicit target exclusion.
- L3: Class setting followed by method override; disabled/default behavior remains unchanged. Constructor mappings count, explicit ignores accepted except required members without a constructor that sets them. Create/update/projection use shared resolution. No runtime overhead or new dependencies.
- L4: Review identified the constructor-parameter-name match as insufficient evidence of required-member initialization. Under strict policy only, diagnose a matching required writable member unless the selected constructor declares SetsRequiredMembers. Preserve the legacy path and avoid duplicate source reads. Added positive/negative generator regressions; local SDK unavailable.
