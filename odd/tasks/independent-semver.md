# Independent SemVer per package

**Objective.** Replace the shared tree version with independent SemVer per package: each package
owns its `Version` and `PackageValidationBaselineVersion`, its changelog and its release tag; the
release workflow publishes only the package named by a `<PackageId>-v<Version>` tag and takes the
release notes from that package's changelog. This is the enabling slice for the ecosystem roadmap
(`ECOSYSTEM.md` §11).
**Branch.** `feat/independent-semver`
**Delivery.** Local commits on the feature branch; push/PR and the first independent release stay
with the owner.
**Test runner.** `dotnet build ResulTus.slnx -c Release`, `dotnet test ResulTus.slnx -c Release`,
`dotnet pack` of the tagged project.

## Specs

**S1 - Per-package version and baseline.** `Directory.Build.props` no longer declares `<Version>` or
`PackageValidationBaselineVersion`; every shipped project in `src/` declares its own `<Version>`
(currently `1.7.0`) and `<PackageValidationBaselineVersion>` (`1.7.0`) in its csproj.
`EnablePackageValidation` stays global.

**S2 - Per-package changelog.** Each shipped package has `src/<Package>/CHANGELOG.md` with a
Keep-a-Changelog-shaped `## [Unreleased]` starting point; release notes for a tagged version are
extracted verbatim from `## [<Version>]` of that package's changelog. The root `CHANGELOG.md`
remains the historical pre-split record.

**S3 - Tag and release workflow.** The release workflow triggers on `<PackageId>-v<Version>` tags
(`*-v*`), derives package and version, requires
`src/<Package>/<Package>.csproj`, verifies its `<Version>` equals the tag version, packs only that
project, requires every produced artifact to carry `<Package>.<Version>`, pushes only that package
and its symbols via Trusted Publishing, mirrors the `.nupkg` to GitHub Packages, attests
provenance, and creates the GitHub Release from that package's changelog section. Missing package,
version mismatch, missing changelog section or unexpected artifact fails before publishing.

**S4 - Documentation.** `odd/specs/versioning.md` states independent SemVer per package, the
per-package tag convention, per-package changelogs and per-package baseline rule; `ECOSYSTEM.md`
records the decision without the transitional note.

**S5 - Verification.** Full Release build/tests stay green; `odd/specs/versioning.md` and
`ECOSYSTEM.md` updated; pack of at least one tagged project validates against its baseline;
all `src` packages have matching version/baseline/changelog files; no other package behavior changes.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2 | inline | done | bde287e |
| T2 | S3 | inline | done | bde287e |
| T3 | S4, S5 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-21).** "La hoja propone SemVer independiente por paquete: es un
cambio de estrategia importante, no un detalle. Esto tiene que ser asi." and "En donde quieras. Y
comenzamos!!" authorizing this as the first implementation slice.
