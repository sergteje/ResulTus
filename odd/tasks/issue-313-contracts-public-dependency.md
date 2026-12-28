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
| T2: Explicit direct core project/package dependency; corrective patches | S1,S3 | package projects/docs | Implemented, CI pending | PR |
| T3: Execute isolated candidate plus public graph before batch credentials; strengthen Contracts smoke | S1,S3 | verifier/self-test/workflow | Implemented, CI pending | PR |
| T4: Verify corrective versions, exact public restores/mirrors/tags/releases | S1,S3 | release CI | Pending | — |
| T5: Advance applicable baselines in separate maintenance PR | S1,S3 | PR/CI | Pending | — |
| T6: Record external consumer acceptance as delegated | S2 | documentation | Done | PR |

## Log

- L1: "De acuerdo hay que acabar de terminar con la subida las issues y las PRs"
- L2: "Sin tocar arquitectura ya lo haré yo o dot"
- L3: Original [second batch](https://github.com/sergteje/ResulTus/actions/runs/52351951438) Created all four archives. Testing and Mapper.SourceGenerators finalized after read-only indexing recovery. Contracts.Mediator 1.2.0 and Contracts.SourceGenerators 1.3.0 match their candidate bytes but fail runtime loading; original versions stay immutable and unfinalized. Contracts 1.3.0 declares only Validation 1.9.0; that actual public dependency asks for core 1.8.0, whereas Contracts was compiled with 1.9.0. The earlier type-enumeration smoke was insufficient. A direct core reference corrects the nuspec. Patch Contracts 1.3.1 first, then its two dependents using the updated runtime. No relisting, deleting, moving tags, or re-uploading original versions. The existing public Contracts 1.3.0 tag/release is retained with its historical provenance; recommend corrected versions once proven.
- L4: The candidate-only CI feed uses all current projects, so a separate mixed candidate/public preflight runs the same consumer before authorization credentials are acquired. The public verifier remains public-only. No claims of external adoption.

- L5: PR #314 merged at `7b4a1e5e1825442734ca35cee60cb6bde18b2ed8`. Exact candidate PR CI [52368900134](https://github.com/sergteje/ResulTus/actions/runs/52368900134) 12/12 passed, dependency review and 19 checks green. Main CI [52370459945](https://github.com/sergteje/ResulTus/actions/runs/52370459945) green. [Release 52370460174](https://github.com/sergteje/ResulTus/actions/runs/52370460174) exact main CI 12/12 and batch-pack job 161989375858 passed all three mixed candidate/public consumers before credentials. Publisher job 161989703402 created Contracts 1.3.1 nupkg and snupkg, then stopped at its bounded index barrier. Receipt artifact 18082661753 contains exactly one Created/success row; independent verification of its ZIP CRC and SHA256 `7c9b6caf7ca143779fca6c77a833f16f2e4f4c8a6b892babad2be92a9fcdb29c`. Both other public jobs explicitly reported no upload attempted (161993218793 / 161993218882). Never replay that publisher.
- L6: Contracts 1.3.1 public verifier 161993218952 passed on attempt 1 after five pending 404s; mirror 161994817455 and finalizer 161995008786 passed. Public/mirror proof artifacts 18080729433 / 18082902401 independently downloaded, ZIP CRC and SHA256 checked. Exact candidate artifact 18082556657, actual nupkg SHA256 `7d9024a67ad9a492c7557b64a152bd068f05bcd174897c3ec781889c48ebeb7e`. Independent public NuGet index includes 1.3.1, HTTP200 archive and uncompressed entry equality (excluding repository signature). Exact tag and non-draft/non-prerelease [GitHub release](https://github.com/sergteje/ResulTus/releases/tag/ResulTus.Contracts-v1.3.1) point to the source commit. The other two corrective version indexes exclude those versions and exact public archives return HTTP404. Fresh two-member manifest is allowed for never-attempted versions only. It references already verified Contracts 1.3.1 and does not change any original manifest, package Version, baseline, source, tag or release. No external acceptance claim.
