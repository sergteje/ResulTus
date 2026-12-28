# Evolution wave 3 release (#310)

Objective: publish the nine additive package updates from reviewed main `b43d0875bca7c284f46d492b9e80d766efbf7098` and verify their applicable real consuming scenarios. Keep #283 and #288 open until actual post-publication Arquitectura acceptance.

## Specs

- S1 — "Hay que hacer todas las issues y PRs"
- S2 — Publish only changed packages with independent SemVer, reviewed OIDC manifests, immutable receipts and public-only restores.
- S3 — "lo que comentas lo podemos verificar en arquitectura"
- S4 — No production deployment, no duplicate upload, no baseline advance before public verification. Preserve branches, tags and current package validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Verify 25 current official stable versions and tags; nine candidate versions/tags absent | S1,S2 | read-only metadata | Done | b43d0875 |
| T2: Stage nine versions and changelogs; introduce only first unique manifest | S1,S2,S4 | PR | Implemented; candidate CI pending | PR |
| T3: Verify five prerequisite releases, exact receipts, tag, public index/archive/restore, mirror and release | S2,S4 | Release CI | Pending | — |
| T4: Introduce second unique dependent manifest only after T3 proof; verify four publications | S2,S4 | PR/Release CI | Pending | — |
| T5: Advance applicable baselines after public verification in separate PR | S4 | PR/Release CI | Pending | — |
| T6: Verify applicable real Arquitectura consumption (including #283/#288) and close issue with evidence | S1,S3 | consumer PR/CI | Pending | — |

## Release plan

Nine versions are staged together, but only five prerequisites are authorized by this new manifest. No existing manifest changes or direct tag/upload operations. Independent review and successful candidate CI precede merging; the existing Release workflow re-verifies exact main, stages immutable packed bytes and uses OIDC. Keep main stable during publication/public verification.

| Package | Current public | New version | Tanda |
|---|---:|---:|---:|
| ResulTus.Analyzers | 1.9.1 | 1.10.0 | 1 |
| ResulTus.Contracts | 1.2.0 | 1.3.0 | 1 |
| ResulTus.Mapper | 1.3.0 | 1.4.0 | 1 |
| ResulTus.Union.SourceGenerators | 0.3.0 | 0.4.0 | 1 |
| ResulTus.Workflow | 0.4.0 | 0.5.0 | 1 |
| ResulTus.Contracts.SourceGenerators | 1.2.0 | 1.3.0 | 2 |
| ResulTus.Mapper.SourceGenerators | 1.3.0 | 1.4.0 | 2 |
| ResulTus.Contracts.Mediator | 1.1.1 | 1.2.0 | 2 |
| ResulTus.Testing | 1.10.1 | 1.11.0 | 2 |

The first five have no dependency or real consumer companion among themselves. Core 1.9.0, Validation 1.9.0 and Union 0.3.0 are already public. The second wave depends on newly published Contracts 1.3.0 and Mapper 1.4.0 (generator companion pins; Contracts.Mediator and Testing project/nuspec edges). Mediator 1.11.0 and Core 1.9.0 are already public. No selected member depends on another selected member in each wave.

## Evidence and limits

- All 25 current stable versions exactly match official NuGet indexes and current exact Git tag versions. Nine proposed stable versions and Git tags are absent. Tag-to-main source comparison confirms the other 16 packages have no functional code changes: only already-applied public baseline maintenance or README documentation where changed. Do not republish docs-only HttpClient or bump unrelated runtime packages.
- Exact prior main CI [52335384887](https://github.com/sergteje/ResulTus/actions/runs/52335384887) 12/12 passed, Pages [52335384908](https://github.com/sergteje/ResulTus/actions/runs/52335384908) passed, all 17 reported official checks passed. #291 closed after full CI; independent candidate analyzer package archive proof recorded on #309. The private code-fix helper is non-packable and adds no consumer dependency. Exactly 25 NuGet packages remain.
- All existing PackageValidationBaselineVersion properties remain unchanged during this PR. After public-only exact restores, advance the six applicable existing baselines (Analyzers, Contracts, Mapper, Workflow, Contracts.Mediator, Testing). The three generator projects do not introduce a baseline.
- If a Created receipt is followed by indexing delay, do not repeat package submission. Confirm exact official index and archive and retry only eligible read-only verification against the immutable receipt/candidate. No new manifest for an already uploaded target. Preserve tag/commit provenance, public restore, mirror and release evidence.
- #283/#288 are code-merged, not yet accepted by the consumer. Verify real multiple-validator scope, ordered report assertions, and applicable fallible mapper/nested contract/union/Workflow/analyzer scenarios in Arquitectura after all nine are publicly restorable. Do not fabricate adoption or measurements. #308 is a separate benchmark-only dependency update, not part of this release.
