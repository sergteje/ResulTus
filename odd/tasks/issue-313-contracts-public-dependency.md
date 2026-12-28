# Correct the Contracts public dependency graph (#313)

Objective: ship the corrective package versions and protect future batch publishing from a source-only dependency graph. Branch: fix/313-public-contracts-dependency. Delivery: reviewed PR, CI, immutable release. Test runner: ReleaseVerification self-test, packed consumers and real NuGet-only consumer.

## Specs

- S1 — "hay que acabar de terminar con la subida las issues y las PRs"
- S2 — "Sin tocar arquitectura ya lo haré yo o dot"
- S3 — Preserve existing APIs and immutable public versions. Never replay a Created upload. Prove the actual dependency graph before publishing.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Diagnose original public restore/load failure | S1,S3 | public archives and run logs | Done | b751bcf0 |
| T2: Explicit direct core project/package dependency; corrective patches | S1,S3 | package projects/docs | Done — exact PR/main CI green | 7b4a1e5e |
| T3: Execute isolated candidate plus public graph before batch credentials; strengthen Contracts smoke | S1,S3 | verifier/self-test/workflow | Done — exact mixed preflight and self-test green | 7b4a1e5e |
| T4: Verify corrective versions, exact public restores/mirrors/tags/releases | S1,S3 | release CI | Done — all three corrective versions verified | 23baaa6b |
| T5: Advance applicable baselines in separate maintenance PR | S1,S3 | PR/CI | Implemented; merge gated by exact CI and negative pack | maintenance PR |
| T6: Record external consumer acceptance as delegated | S2 | documentation | Done — delegated/not executed | maintenance PR |

## Log

- L1: "De acuerdo hay que acabar de terminar con la subida las issues y las PRs"
- L2: "Sin tocar arquitectura ya lo haré yo o dot"
- L3: Original [second batch](https://github.com/sergteje/ResulTus/actions/runs/52351951438) Created all four archives. Testing and Mapper.SourceGenerators finalized after read-only indexing recovery. Contracts.Mediator 1.2.0 and Contracts.SourceGenerators 1.3.0 match their candidate bytes but fail runtime loading; original versions stay immutable and unfinalized. Contracts 1.3.0 declares only Validation 1.9.0; that actual public dependency asks for core 1.8.0, whereas Contracts was compiled with 1.9.0. The earlier type-enumeration smoke was insufficient. A direct core reference corrects the nuspec. Patch Contracts 1.3.1 first, then its two dependents using the updated runtime. No relisting, deleting, moving tags, or re-uploading original versions. The existing public Contracts 1.3.0 tag/release is retained with its historical provenance; recommend corrected versions once proven.
- L4: The candidate-only CI feed uses all current projects, so a separate mixed candidate/public preflight runs the same consumer before authorization credentials are acquired. The public verifier remains public-only. No claims of external adoption.

- L5: PR #314 merged at `7b4a1e5e1825442734ca35cee60cb6bde18b2ed8`. Exact candidate PR CI [52368900134](https://github.com/sergteje/ResulTus/actions/runs/52368900134) 12/12 passed, dependency review and 19 checks green. Main CI [52370459945](https://github.com/sergteje/ResulTus/actions/runs/52370459945) green. [Release 52370460174](https://github.com/sergteje/ResulTus/actions/runs/52370460174) exact main CI 12/12 and batch-pack job 161989375858 passed all three mixed candidate/public consumers before credentials. Publisher job 161989703402 created Contracts 1.3.1 nupkg and snupkg, then stopped at its bounded index barrier. Receipt artifact 18082661753 contains exactly one Created/success row; independent verification of its ZIP CRC and SHA256 `7c9b6caf7ca143779fca6c77a833f16f2e4f4c8a6b892babad2be92a9fcdb29c`. Both other public jobs explicitly reported no upload attempted (161993218793 / 161993218882). Never replay that publisher.
- L6: Contracts 1.3.1 public verifier 161993218952 passed on attempt 1 after five pending 404s; mirror 161994817455 and finalizer 161995008786 passed. Public/mirror proof artifacts 18080729433 / 18082902401 independently downloaded, ZIP CRC and SHA256 checked. Exact candidate artifact 18082556657, actual nupkg SHA256 `7d9024a67ad9a492c7557b64a152bd068f05bcd174897c3ec781889c48ebeb7e`. Independent public NuGet index includes 1.3.1, HTTP200 archive and uncompressed entry equality (excluding repository signature). Exact tag and non-draft/non-prerelease [GitHub release](https://github.com/sergteje/ResulTus/releases/tag/ResulTus.Contracts-v1.3.1) point to the source commit. The other two corrective version indexes exclude those versions and exact public archives return HTTP404. Fresh two-member manifest is allowed for never-attempted versions only. It references already verified Contracts 1.3.1 and does not change any original manifest, package Version, baseline, source, tag or release. No external acceptance claim.

- L7: PR #315 merged at `23baaa6b9ba3975fe2c280eac6d9db760b195aad`, candidate CI [52373729290](https://github.com/sergteje/ResulTus/actions/runs/52373729290) and dependency review green, all 18 reported checks passed; exact main CI [52374930496](https://github.com/sergteje/ResulTus/actions/runs/52374930496) green. [Release 52374930389](https://github.com/sergteje/ResulTus/actions/runs/52374930389) exact main CI 12/12 and mixed candidate/public consumers passed (162005948772). Original publisher 162006279016 created the two nupkg archives and Mediator symbols. Candidate artifact 18083137943 SHA256 `1cf8c591b196d97bd079301b82bf37b76522414402f1f3445409df3f17e732c7`, receipt artifact 18083857106 SHA256 `de76170e2ee9d06b5a42e07402e12c477513798fd6673ce19b3b6b596a1df1b4`. Public verifier 162006578655 passed for Contracts.Mediator 1.2.1; Contracts.SourceGenerators 1.3.1 first verifier 162006578802 timed out on 12 pending HTTP404s. Retried only that read-only verifier, never the successful original publisher. Attempt 2 public verifier 162012596365 passed (zero 404s), both mirrors/finalizers green, entire release attempt 2 success. The verifier logs show exact public ZIP entries/commit matched and isolated NuGet.org-only restore/execution passed; mirror/finalization jobs checked immutable candidate and proof digests. Both exact tags and non-draft/non-prerelease releases independently checked on the merge SHA. The offline local executor prevented a second independent archive download for these two versions; the actual Actions public-only verifier and digest-checked proof artifacts provide the publication evidence.

| Corrective dependent | Public proof artifact | Final mirror proof artifact | Public verifier |
|---|---|---|---|
| Contracts.Mediator 1.2.1 | 18082794996 (`f41d9df580a78305091616c10e9c6de22d725fb7a9e60ba53ea40c45ee00ce33`) | 18083808494 (`4559fea2e03c8ecbb5234ae59cab0ba6cb71d6ea4e3629e9102dab1d96f9ee5c`) | 162006578655 (attempt 1) |
| Contracts.SourceGenerators 1.3.1 | 18085745554 (`f8005e9ec7636edb3307f156fbb9b2780952aaeef44213ac2191fcafc040622c`) | 18084662552 (`741d2b63cd067688a7030533dd270bdccb138ac6ec38805064bb99747b8c9caa`) | 162012596365 (attempt 2) |

- L8: All three corrective versions now fully verified. Six existing baselines advanced in separate maintenance after public proof; no source or version changes. #283/#288 repo-local acceptance closed with exact CI and public proof, no Arquitectura action. Maintenance merge requires CI + disposable Testing 1.11.0 negative API pack per versioning policy. See #310 ODD for complete historical evidence and final acceptance links.
