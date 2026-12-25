# The ResulTus versioning strategy

This document is a durable specification: it tells every contributor and consumer what the
version numbers mean now and what they promise from 1.0 on.

## Versioning scheme

ResulTus follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html) with
[Keep a Changelog](https://keepachangelog.com/) for documentation. A version is always
`MAJOR.MINOR.PATCH` and any prerelease is published with a SemVer prerelease suffix (`-rc.1`) and
never released from the same version that already shipped.

**Each package has its own independent SemVer lifecycle.** `ResulTus`, `ResulTus.Extensions`,
`ResulTus.Mediator`, and every other package carry their own `Version`,
`PackageValidationBaselineVersion`, `src/<Package>/CHANGELOG.md` and release tag. A package can
patch, add features or ship a major release without forcing the same version on unrelated packages.

## The 0.x contract — while the API is still informing itself

- 0.x releases are for early adopters and their feedback; **every minor update can carry a
  breaking change, including removals**. Patches within a 0.x minor line must preserve its
  released public surface, just as stable patches do.
  For runtime packages such as `ResulTus.Union` and `ResulTus.Workflow`, keep the published
  minor as the package-validation baseline to enforce that promise. If a deliberately breaking
  0.x minor transition cannot pass the preceding baseline, clear that package's baseline only
  for the reviewed transition, alongside the API snapshot and `### Breaking` changelog entry.
  Reinstate the newly released baseline after publication; never disable validation globally.
- The package changelog marks breaking entries in a `### Breaking` subsection so an upgrade never
  requires reading prose with a hunting eye.
- The public surface is recorded by the API-compatibility snapshots under
  `tests/ResulTus.ApiCompat.Tests/PublicApi` — one text file per shipped assembly. A change to any
  of these files **must be deliberate** and appear in the same commit as the change itself.
- The analyzers' diagnostic ids (`RESULT001`–`RESULT009`), the error-factory generator's
  (`RESULTGEN001`–`RESULTGEN004`), the mediator generator's (`RESULTMED001`–`RESULTMED004`), the
  contract generator's (`RESULTCONTRACT001`–`RESULTCONTRACT008`), the mapper generator's
  (`RESULTMAP001`–`RESULTMAP007`) and the union generator's
  (`RESULTUNION001`–`RESULTUNION004`) are part of the contract: their fires must not change
  meaning without a version bump and a changelog entry.

## The 1.0 promise — the surface freezes

When a package ships `1.0.0`, every `MAJOR` version change is a breaking change and nothing else
is. The exact definition of *breaking* from that day is mechanical, checked by the
API-compatibility tests from the checked-in snapshots:

- **Adding** a member to a public type, a whole new type, or a new package — a `MINOR` bump.
- **Changing** a member's signature, its parameter types, its return type or its accessibility — a
  `MAJOR` bump.
- **Removing** a member, deleting a public type or removing an entire package — a `MAJOR` bump.
- **Adding a member to a public interface** is breaking for implementers and is treated as a
  `MAJOR` change (or added through a new interface instead); package validation fails otherwise.
- **Changing behavior** while the shape stays — judged per case; contract guarantees live in the
  docstrings and the specs, so the mutation of a contract also counts as a break even when it is
  invisible to the compiler.

Between `MAJOR` versions: `MINOR` for added surface, `PATCH` for fixes only. Every use of the
snapshot tests gates this.

A second gate runs when a package is packed, not when it is built: `EnablePackageValidation` in
`Directory.Build.props` compares the packed surface against the package's
`PackageValidationBaselineVersion` and fails `dotnet pack` on a break. Each package owns its
baseline (in `src/<Package>/<Package>.csproj`) and moves it forward when a new minor or major of
that package ships, so the comparison always targets a version consumers actually have. A baseline
must already exist on the feed, so it is bumped in the change **after** the release, never in the
release commit itself, which would compare the new version against itself.

### Post-release baseline checklist

1. After a successful minor or major publication, verify the exact package version is restorable
   from NuGet.org alone using an empty temporary package cache (no local or mirror feed).
2. In a separate maintenance change, advance only that package's `PackageValidationBaselineVersion`
   to the now-public release. Do not change `Version`, create another tag or republish the package.
   For 0.x runtime packages, reinstate or advance the baseline after each released minor as above.
3. Run Release pack with package validation enabled and the CI packed-consumer gate. A deliberate
   removal of a newly released API in a disposable checkout should fail pack with an API
   compatibility diagnostic; do not retain the removal or broaden suppressions to make it pass.

## The deprecation policy

1. A member that will be removed is marked `[Obsolete]` (with the replacement and the version where
   the removal happens) at least one minor release before deletion.
2. The same version's package changelog names the removal under a `### Deprecated` subsection.
3. The removal itself happens only in a `MAJOR` release and reuses that version's bump.

## Publishing flow

A release is a `<PackageId>-v<Version>` tag (for example `ResulTus.Mediator-v1.8.0`). The release
workflow derives the package and version from the tag, requires `src/<Package>/<Package>.csproj`,
verifies its `<Version>` equals the tag version, packs only that project, requires every produced
artifact to carry `<Package>.<Version>`, extracts the notes verbatim from `## [<Version>]` of
`src/<Package>/CHANGELOG.md`, and only then publishes that package and its symbols to nuget.org
(Trusted Publishing), mirrors the `.nupkg` to GitHub Packages and creates the GitHub Release. The
root `CHANGELOG.md` remains the historical record before the split. A read-only public verification
job polls the exact NuGet.org ID/version, validates the candidate's uncompressed file contents
and performs an isolated public-only consumer restore before the mirror and GitHub release.
A duplicate receipt is not a new publication; see [verification and recovery](../../scripts/ReleaseVerification/README.md).
A reviewed version PR may instead add a single new manifest under `.github/release-batches/`
to explicitly publish its listed package versions from the same commit and one verified feed.
The original individual tag path remains available; [batch manifest and recovery rules](../../.github/release-batches/README.md)
preserve independent SemVer, package verification and exact immutable tags. A published version is
immutable; a defect never re-publishes the same version and ships under the next version instead.

## Package identity and cross-package compatibility

Packages are released independently; a consumer can combine different package versions. A package
that references another ResulTus package declares a compatible dependency version through its
project/package reference, and a coordinated change to a shared dependency uses compatible version
ranges or coordinated releases. Every ResulTus package keeps the same target frameworks so any
package version can resolve the core and siblings.

## Public snapshot format

The CLI and contract tests compare ordinal line counts, independent of order. An ambiguous
rendered signature stops generation. Generic method parameters appear in declaration order,
followed after the return type by runtime constraints. Constraint types use ordinal order.
Type lines include kind, abstract/sealed (or static) class modifiers, base or enum underlying type,
and the implemented interfaces not supplied by the base class, in ordinal order. Only public
accessors appear; `init` and `set` differ. Value, ref, out, in and ref-readonly parameter/return
directions are explicit where applicable. Optional constants use invariant formatting and escaped strings.
A null metadata default is spelled `default`.

These reflection snapshots do not distinguish nullable annotations, `notnull`, `unmanaged`
versus `struct`. Framework interfaces supplied by an inherited base type are represented by that
base identity. Keep package validation and
source review as complementary checks.

Regenerate with `dotnet run --project scripts/ApiSnapshot -- --write`, repeat to check
stability, and run `dotnet run --project scripts/ApiSnapshot -- --check` before reviewing the diff.
