# Post-EVO package validation baseline maintenance (#403)

Objective: compare future packed API surfaces against the newly public minor versions, without changing the packages' distributed dependency minimums. Branch: chore/post-evo-baselines-403. Base: 2db9a75d4e2488c910112639f608acd145c4e4dc. Delivery: property-only maintenance after publication; runner: public-only SDK restore followed by full Release pack/compatibility CI.

## Specs

- S1 — "Continuamos". Apply the existing post-release maintenance policy to the completed EVO.
- S2 — Versioning specification: "In a separate maintenance change, advance only that package's `PackageValidationBaselineVersion` to the now-public release. Do not change `Version`, create another tag or republish the package."
- S3 — Preserve the Diagnostics patch-line baseline and intentionally absent compiler-only baselines. Do not modify product source, references, API snapshots, dependency metadata, release workflow or published versions.
- S4 — Prove all ten exact new baselines are publicly restorable, then pack with validation enabled and compare dependency graphs to the exact public archives. Retain the normal API, packed-consumer, compiler and Native AOT gates.

## Tasks

| Task | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| Verify 25 current official package identities and ten baseline restores | S1/S2/S4 | isolated proof | Done | 5d7860a9 |
| Advance exactly ten independent comparison properties | S2/S3 | metadata | Prepared | Candidate |
| Verify existing package validation and unchanged nuspec graphs, exact CI | S4 | isolated proof and PR CI | Pending | — |

## Log

- L1 — Continuamos
- L2 — The owner-approved maintenance scope follows the existing versioning strategy. All 25 declared package versions were verified on the public NuGet index and via exact archive HTTP 200 and CRC validation. No new release is required.
- L3 — Public-only SDK restore proof [52810957551](https://github.com/sergteje/ResulTus/actions/runs/52810957551), job 163472269643, succeeded with SDK 11.0.101. Each of the ten exact baseline packages was the sole direct package in a fresh net10 consumer and a fresh isolated cache with NuGet.org as the only source; each installed archive matched its exact official CRC-verified bytes, without pinning any transitive dependency in the consumer. Artifact 18264509731 SHA256 `a2db58b655aec88f7938b9aacd3622d20ab0ea9dc30a940707d0d7aa5f3b1281`. The resulting proof is separate from the metadata-only candidate.
- L4 — Advance only the ten comparison properties listed in #403; the current package versions, production code, project/package references, existing validation gates, compiler-specific absent baselines and patch-line Diagnostics baseline remain unchanged. No tag or publication. Canonical full CI plus candidate pack/nuspec comparison remains mandatory.
