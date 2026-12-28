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
