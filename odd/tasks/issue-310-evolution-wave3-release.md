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
| T2: Stage nine versions and changelogs; introduce only first unique manifest | S1,S2,S4 | PR | Done | 5b7823fc |
| T3: Verify five prerequisite releases, exact receipts, tag, public index/archive/restore, mirror and release | S2,S4 | Release CI | Done | 5b7823fc |
| T4: Introduce second unique dependent manifest only after T3 proof; verify four publications | S2,S4 | PR/Release CI | Manifest prepared; candidate CI/publication pending | PR |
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

## Tanda 1 — actual public verification (completed)

- Version/changelog + first manifest PR #311 exact merged main `5b7823fcd845692aa93af3adbdd5d0b9b5675efa`, tree `74a75e23cb24431421aa3bb1c5fabfa6069a7970`. Ordinary push [CI 52339436302](https://github.com/sergteje/ResulTus/actions/runs/52339436302) 12/12 passed, Pages [52339436331](https://github.com/sergteje/ResulTus/actions/runs/52339436331) success. Release [52339436291](https://github.com/sergteje/ResulTus/actions/runs/52339436291) reverified exact main, batch-pack and batch-publish successful on attempt 1. Receipt artifact 18068853028 SHA256 `09d60b9187b23f084bc38ac2d11ffb11aac0cb42ab01abadb1e54f7eeab490ef` CRC pass: exactly five Created/success receipts. Candidate artifact 18067849054 SHA256 `70fbf4a57448e5a69acd94de791f0edb9cd2ca4a517dfcc487fd1dc878f064e7` CRC pass: five .nupkg and three .snupkg. All five upload receipts occurred 16:52:16–21 UTC, three symbol receipts Created as well.
- Attempt 1 public verifiers each reached IndexingTimeout after 12 HTTP 404 responses. Waited for official NuGet index and direct archive HTTP 200, independently verified archive CRC, manifest ID/version/repository commit and every uncompressed entry SHA256 against immutable candidate (excluding NuGet's repository signature only). Once the exact version was public, retried **only its read-only public verifier**, serially, never publish or all-failed jobs. All five final public restore/consumer, mirror and finalizers passed; attempt 6 overall success, 30 applicable jobs green and six expected single-tag skips. Original receipt/candidate artifacts only; no duplicate upload. Latest main checks 47 success + six expected skips, zero failure.
- All five Git tags resolve exactly to `5b7823fcd845692aa93af3adbdd5d0b9b5675efa` and GitHub Releases are non-draft/non-prerelease. Public and mirror proof artifacts below were downloaded and independently verified CRC, matching TSV identity/version/commit/candidate SHA256.

| Package | Successful public verifier (attempt) | Public proof / mirror proof artifact | Exact immutable candidate SHA256 |
| --- | --- | --- | --- |
| Mapper 1.4.0 | 161906439992 (2) | 18071257567 / 18072666181 | f6976b89353fff2d9ea595558c620bc28e2112a6df3bf75e9e9813a776b1596d |
| Contracts 1.3.0 | 161909234740 (3) | 18070374495 / 18070663976 | 30d5d3492b1cfefad9995f15c8f440af9ee3995d8185d4ad43490f8b3d92d4b2 |
| Union.SourceGenerators 0.4.0 | 161910733204 (4) | 18072811170 / 18073565089 | 840e9959b2fc51f6f9819c81e25dd2725cd832b9fb74cc06e6a2470b00495914 |
| Workflow 0.5.0 | 161911680816 (5) | 18071713965 / 18073245836 | 610b3575a68655bc9ed4a276d1e34e976059f0494c543a2bf420ecb453e84d37 |
| Analyzers 1.10.0 | 161912471056 (6) | 18072531893 / 18072831486 | 05386399793399cf57df78b3a0a2250f1a60fa4f0a3f73addeb2f3aa935c5b25 |

The four remaining versions have not been uploaded or tagged. Add only a second new unique manifest for Contracts.SourceGenerators 1.3.0, Mapper.SourceGenerators 1.4.0, Contracts.Mediator 1.2.0 and Testing 1.11.0. Their declared prerequisites and exact compiler companions (Contracts 1.3.0 and Mapper 1.4.0 above, plus existing Mediator 1.11.0 and Core 1.9.0) are public. No version, changelog, baseline, first manifest, workflow or product changes in this second PR. Candidate CI required before authorized merge.
