# Evolution wave 2 release

Objective: publish all 13 independent additive versions from reviewed main `8b46da58445b1611f45ff5b62d88a85f95c1ed7d`. Issue #276 stays open until public verification for every package.

## Specs

- S1 — Publish additive evolution packages and tags after verified CI.
- S2 — Preserve exact publish receipts, candidate provenance, independent SemVer, and read-only recovery. Do not retry Created uploads.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Verify 25 current package versions/tags and 13 absent candidates | S1 | inline | Done | 8b46da58445b1611f45ff5b62d88a85f95c1ed7d |
| T2: Version all 13 and add wave 1 manifest | S1/S2 | PR | Done | 200797e3 |
| T3: Verify wave 1 public archive, symbols, mirror, tag, release | S2 | CI | Done | 200797e3 |
| T4: Introduce uniquely named wave 2 manifest only after wave 1 proof | S1/S2 | PR | Prepared; CI pending | PR |
| T5: Verify all wave 2 public proofs then introduce wave 3 manifest | S1/S2 | PR | Pending | — |
| T6: Verify final public proof; separate baseline maintenance | S2 | PR/CI | Pending | — |

## Release plan

Version/changelog changes are reviewed together. Only the first manifest is introduced in this PR. No new dependencies, no existing manifest edited, no baseline advanced. Each later manifest must be a separate reviewed commit after exact public proof of all required earlier prerequisites, with main kept stable until release preflight and verification complete.

- Wave 1, independent prerequisites and already-public Contracts 1.2.0 companion: ResulTus-v1.9.0, ResulTus.Mapper-v1.3.0, ResulTus.Mediator-v1.11.0, ResulTus.Contracts.SourceGenerators-v1.2.0.
- Wave 2, once Core, Mapper and Mediator are public: ResulTus.Collections-v1.10.0, ResulTus.Extensions-v1.10.0, ResulTus.Mapper.SourceGenerators-v1.3.0, ResulTus.Mediator.SourceGenerators-v1.12.0, ResulTus.Union-v0.3.0, ResulTus.Workflow-v0.4.0, ResulTus.Validation.FluentValidation-v1.10.0, ResulTus.AspNetCore-v1.13.0.
- Wave 3, once Union 0.3.0 is public: ResulTus.Union.SourceGenerators-v0.3.0.

All 25 prior versions were checked directly against official NuGet stable indexes and exact Git tags. All 13 proposed versions and tags were absent. Thirteen nonempty Unreleased sections contain additive APIs/features; package-specific minor versions and changelogs preserve independent lifecycle. No reupload of existing versions. Public-only restore and immutable tag/release proof must precede baseline updates in a dedicated maintenance change.

## Wave 1 verification

- Exact merged main `200797e39f42a6e080f3cf496873c98600bae36d`: CI 52011019237, Docs 52011019235 and Release 52011019193 successful. Batch receipt artifact 17935968662: four Created uploads, no duplicate; three runtime packages also produced symbol receipts, compiler package intentionally has no symbols.
- Four exact public content/restore, mirror and GitHub release proofs passed. Official NuGet indexes confirmed all four versions publicly available, tags target exact merge and GitHub releases non-draft. Mediator indexing lag recovered in its read-only proof, without rerunning uploads.
- Wave 2 eight candidate versions and exact tags rechecked absent. Main unchanged. Existing public prerequisites Core 1.9.0, Mapper 1.3.0, Mediator 1.11.0 and Validation 1.9.0 satisfy second manifest; no selected package depends on another selected member. Union.SourceGenerators remains reserved for wave 3.
