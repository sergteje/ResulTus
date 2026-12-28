# Evolution wave 3 release (#310)

Objective: publish the nine additive package updates from reviewed main `b43d0875bca7c284f46d492b9e80d766efbf7098` and verify their applicable real consuming scenarios. Original scope included external acceptance; the owner later explicitly delegated all Arquitectura work to himself or dot. Close only with ResulTus-owned acceptance, exact effective public versions and baseline evidence; do not claim external acceptance.

## Specs

- S1 — "Hay que hacer todas las issues y PRs"
- S2 — Publish only changed packages with independent SemVer, reviewed OIDC manifests, immutable receipts and public-only restores.
- S3 — "lo que comentas lo podemos verificar en arquitectura"
- S4 — No production deployment, no duplicate upload, no baseline advance before public verification. Preserve branches, tags and current package validation.
- S5 — "Sin tocar arquitectura ya lo haré yo o dot".

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Verify 25 current official stable versions and tags; nine candidate versions/tags absent | S1,S2 | read-only metadata | Done | b43d0875 |
| T2: Stage nine versions and changelogs; introduce only first unique manifest | S1,S2,S4 | PR | Done | 5b7823fc |
| T3: Verify five prerequisite releases, exact receipts, tag, public index/archive/restore, mirror and release | S2,S4 | Release CI | Done | 5b7823fc |
| T4: Introduce second unique dependent manifest only after T3 proof; verify four publications | S2,S4 | PR/Release CI | Done — two original dependents verified; two superseded after runtime failures; see corrective release evidence below | b751bcf0 |
| T5: Advance applicable baselines after public verification in separate PR | S4 | PR/Release CI | Implemented; merge gated by CI and disposable negative pack | maintenance PR |
| T6: ResulTus-owned acceptance (#283/#288); external consumption delegated/not performed | S1,S3,S5 | repository tests, public proof | Done — both issues closed with repository evidence; external consumption delegated | — |

## Original release plan (historical)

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

- At planning reference `b43d0875` all 25 then-current stable versions exactly matched official NuGet indexes and current exact Git tag versions. Nine proposed stable versions and Git tags are absent. Tag-to-main source comparison confirms the other 16 packages have no functional code changes: only already-applied public baseline maintenance or README documentation where changed. Do not republish docs-only HttpClient or bump unrelated runtime packages.
- Exact prior main CI [52335384887](https://github.com/sergteje/ResulTus/actions/runs/52335384887) 12/12 passed, Pages [52335384908](https://github.com/sergteje/ResulTus/actions/runs/52335384908) passed, all 17 reported official checks passed. #291 closed after full CI; independent candidate analyzer package archive proof recorded on #309. The private code-fix helper is non-packable and adds no consumer dependency. Exactly 25 NuGet packages remain.
- All existing PackageValidationBaselineVersion properties remain unchanged during this PR. After public-only exact restores, advance the six applicable existing baselines (Analyzers, Contracts, Mapper, Workflow, Contracts.Mediator, Testing). The three generator projects do not introduce a baseline.
- If a Created receipt is followed by indexing delay, do not repeat package submission. Confirm exact official index and archive and retry only eligible read-only verification against the immutable receipt/candidate. No new manifest for an already uploaded target. Preserve tag/commit provenance, public restore, mirror and release evidence.
- At planning time #283/#288 were code-merged, not yet accepted by the external consumer. The owner later explicitly delegated Arquitectura consumption; the repository's own multiple-validator and ordered report assertions provide the scoped acceptance below. Do not fabricate adoption or measurements. #308 merged separately (benchmark-only dependency update), not part of these packages.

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

At completion of Tanda 1 the four remaining versions had not been uploaded or tagged. The subsequent PR added only a second new unique manifest for Contracts.SourceGenerators 1.3.0, Mapper.SourceGenerators 1.4.0, Contracts.Mediator 1.2.0 and Testing 1.11.0. Their declared prerequisites and exact compiler companions (Contracts 1.3.0 and Mapper 1.4.0 above, plus existing Mediator 1.11.0 and Core 1.9.0) are public. No version, changelog, baseline, first manifest, workflow or product changes in this second PR. Candidate CI required before authorized merge.


## Tanda 2 — historical release and dependency defect

- PR #312 merged at `b751bcf0e945171bd3580af4a3cad13bb526dbce`; [main CI 52351951401](https://github.com/sergteje/ResulTus/actions/runs/52351951401) green. [Release 52351951438](https://github.com/sergteje/ResulTus/actions/runs/52351951438) original publisher succeeded, receipt artifact 18075600254 (SHA256 `debc0c0e46147ec58cc07c9f223da420b098ee0b17b5004b80e7ff975d3f906a`) has exactly four Created/success entries. Candidate 18072339780 SHA256 `737d1e29e5205f6404e8dbaa80e77eeafb683d4d67099cee1f24a949594eec15`. Independently downloaded, CRC and public HTTP200 archives matched every uncompressed entry excluding repository signature. Retried only individual read-only verifiers; never replayed publisher.

| Original version | Public proof / mirror | Exact candidate SHA256 | Outcome |
|---|---|---|---|
| Testing 1.11.0 | 18080386699 / 18081066670 | c7715a9d8bc7832d79398ccaef7d3dd39f3c591d25e847c77e2e98d92d6b59a4 | verified, exact tag/release on b751bcf0 |
| Mapper.SourceGenerators 1.4.0 | 18080516650 / 18081535237 | e5d2f500de4fdc1ebe74ef159b70a32f29294d40b6bbe46387f9e4a498892be8 | verified, exact tag/release on b751bcf0 |
| Contracts.Mediator 1.2.0 | — | 26316b8d913f9f7ce7495627026828d563c1183dbeb6120e579a30b24ad23c1c | Created, exact archive, public runtime failed (161975649908) |
| Contracts.SourceGenerators 1.3.0 | — | 9b1ad361028a3e9f56f12123d4d11e7b93a6df2fa1add84c71511ab131b748de | Created, exact archive, public runtime failed (161976646664) |

- Contracts 1.3.0 passed the original type-enumeration smoke, but its nuspec only pinned Validation 1.9.0; the actual published Validation depends on core 1.8.0, while Contracts was compiled against core 1.9.0. Original dependent runtime failure is real; both immutable original versions remain public but unfinalized, not falsely marked verified. The historical Contracts 1.3.0 tag/release remains unchanged. #313/#314 correct the direct dependency and add a real validation smoke plus mixed candidate/public preflight before OIDC. No deletion, relisting or reupload.

## Corrective publications

- PR #314 merged at `7b4a1e5e1825442734ca35cee60cb6bde18b2ed8`: PR CI 52368900134 12/12, 19 raw checks and main CI 52370459945 green. [Release 52370460174](https://github.com/sergteje/ResulTus/actions/runs/52370460174) exact main CI + mixed three-package consumer passed; publisher created Contracts 1.3.1 and symbols only. Bounded index barrier prevented both dependents from being attempted. Receipt 18082661753 and candidate 18082556657 independently CRC/digest verified. Contracts 1.3.1 public verifier 161993218952, mirror 161994817455 and finalizer 161995008786 all passed on attempt 1; proof 18080729433 / 18082902401, exact archive/index verified, SHA256 `7d9024a67ad9a492c7557b64a152bd068f05bcd174897c3ec781889c48ebeb7e`. Exact tag and non-draft release at 7b4a1e5e. Both dependent archives returned 404 and absent index before new manifest #315. See [#313 ODD](issue-313-contracts-public-dependency.md). PR #315 merged at `23baaa6b9ba3975fe2c280eac6d9db760b195aad`, candidate CI [52373729290](https://github.com/sergteje/ResulTus/actions/runs/52373729290) and dependency review green, all 18 reported checks passed; exact main CI [52374930496](https://github.com/sergteje/ResulTus/actions/runs/52374930496) green. [Release 52374930389](https://github.com/sergteje/ResulTus/actions/runs/52374930389) exact main CI 12/12 and mixed candidate/public consumers passed (162005948772). Original publisher 162006279016 created the two nupkg archives and Mediator symbols. Candidate artifact 18083137943 SHA256 `1cf8c591b196d97bd079301b82bf37b76522414402f1f3445409df3f17e732c7`, receipt artifact 18083857106 SHA256 `de76170e2ee9d06b5a42e07402e12c477513798fd6673ce19b3b6b596a1df1b4`. Public verifier 162006578655 passed for Contracts.Mediator 1.2.1; Contracts.SourceGenerators 1.3.1 first verifier 162006578802 timed out on 12 pending HTTP404s. Retried only that read-only verifier, never the successful original publisher. Attempt 2 public verifier 162012596365 passed (zero 404s), both mirrors/finalizers green, entire release attempt 2 success. The verifier logs show exact public ZIP entries/commit matched and isolated NuGet.org-only restore/execution passed; mirror/finalization jobs checked immutable candidate and proof digests. Both exact tags and non-draft/non-prerelease releases independently checked on the merge SHA. The offline local executor prevented a second independent archive download for these two versions; the actual Actions public-only verifier and digest-checked proof artifacts provide the publication evidence.

| Corrective dependent | Public proof artifact | Final mirror proof artifact | Public verifier |
|---|---|---|---|
| Contracts.Mediator 1.2.1 | 18082794996 (`f41d9df580a78305091616c10e9c6de22d725fb7a9e60ba53ea40c45ee00ce33`) | 18083808494 (`4559fea2e03c8ecbb5234ae59cab0ba6cb71d6ea4e3629e9102dab1d96f9ee5c`) | 162006578655 (attempt 1) |
| Contracts.SourceGenerators 1.3.1 | 18085745554 (`f8005e9ec7636edb3307f156fbb9b2780952aaeef44213ac2191fcafc040622c`) | 18084662552 (`741d2b63cd067688a7030533dd270bdccb138ac6ec38805064bb99747b8c9caa`) | 162012596365 (attempt 2) |

## Effective verified versions and maintenance

All nine effective package identities are publicly verified: six original versions plus three corrective replacements. The three historical affected versions remain immutable; the two failed dependent versions are publicly visible, but not finalized, and must not be presented as complete releases. No repeated Created upload, no new packages.

| Effective package | Version | Exact release/tag commit |
|---|---|---|
| ResulTus.Analyzers | [1.10.0](https://github.com/sergteje/ResulTus/releases/tag/ResulTus.Analyzers-v1.10.0) | `5b7823fc` |
| ResulTus.Contracts | [1.3.1](https://github.com/sergteje/ResulTus/releases/tag/ResulTus.Contracts-v1.3.1) | `7b4a1e5e` |
| ResulTus.Mapper | [1.4.0](https://github.com/sergteje/ResulTus/releases/tag/ResulTus.Mapper-v1.4.0) | `5b7823fc` |
| ResulTus.Union.SourceGenerators | [0.4.0](https://github.com/sergteje/ResulTus/releases/tag/ResulTus.Union.SourceGenerators-v0.4.0) | `5b7823fc` |
| ResulTus.Workflow | [0.5.0](https://github.com/sergteje/ResulTus/releases/tag/ResulTus.Workflow-v0.5.0) | `5b7823fc` |
| ResulTus.Testing | [1.11.0](https://github.com/sergteje/ResulTus/releases/tag/ResulTus.Testing-v1.11.0) | `b751bcf0` |
| ResulTus.Mapper.SourceGenerators | [1.4.0](https://github.com/sergteje/ResulTus/releases/tag/ResulTus.Mapper.SourceGenerators-v1.4.0) | `b751bcf0` |
| ResulTus.Contracts.Mediator | [1.2.1](https://github.com/sergteje/ResulTus/releases/tag/ResulTus.Contracts.Mediator-v1.2.1) | `23baaa6b` |
| ResulTus.Contracts.SourceGenerators | [1.3.1](https://github.com/sergteje/ResulTus/releases/tag/ResulTus.Contracts.SourceGenerators-v1.3.1) | `23baaa6b` |

| Package | Old baseline | New verified public baseline |
|---|---|---|
| ResulTus.Analyzers | 1.9.0 | 1.10.0 |
| ResulTus.Contracts | 1.2.0 | 1.3.1 |
| ResulTus.Mapper | 1.3.0 | 1.4.0 |
| ResulTus.Workflow | 0.4.0 | 0.5.0 |
| ResulTus.Contracts.Mediator | 1.1.0 | 1.2.1 |
| ResulTus.Testing | 1.10.0 | 1.11.0 |

The three generator projects remain without a baseline property. This maintenance changes only the six existing baseline properties and records evidence; no API, dependency, Version, manifest, changelog, tag or release changes. Required before merging: exact candidate CI, packed package validation and one disposable checkout negative pack removing only Testing's new public `ReportAssertions` type, requiring CP0001/CP0002 against public Testing 1.11.0. No removed API or diagnostic suppression is retained. The final acceptance run IDs and main CI will be recorded on the maintenance PR and issue.

- #288 closed with [repo-local acceptance](https://github.com/sergteje/ResulTus/issues/288#issuecomment-8162094129): 39/39 Testing tests on every net8–11, exact public Testing release, isolated import fixture, sync/async typed/null, duplicate/path/code, cancellation/fault coverage.
- #283 closed with [repo-local acceptance](https://github.com/sergteje/ResulTus/issues/283#issuecomment-8163248499): 26/26 Contracts.Mediator tests per net8–11, isolated real DI scope with composite, ordered fail/collect, mapper/handler behavior and cancellation, correct public 1.2.1 release. External integration is delegated to Sergio or dot; neither execution nor measurements in Arquitectura are claimed.
