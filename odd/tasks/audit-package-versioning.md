# Audit package versioning

**Objective.** Prepare new independent SemVer package versions for the three source-code audit changes merged into main.
**Branch.** `chore/version-audit-packages`
**Delivery strategy.** One reviewable PR; no release tags or package publication.
**Test runner.** Release CI and structural version/changelog validation.

## Specs

**S1** — Owner request: "Pues arregla ambas. Además de lo que se ha subido a main creo que hay que subir de versión a los paquetes nuget lo mismo con estas 2".
Bump only the changed packages: Resilience 1.1.1, HttpClient 1.8.1, Serialization 1.9.0, according to `odd/specs/versioning.md`. The two remaining feature PRs carry their own version changes.
**S2** — Same owner request: keep each package's release notes and version aligned, retaining the existing published package validation baseline. CI-only changes do not require a NuGet package version bump.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2 | inline | implemented, review pending | this commit |
| T2 | S1, S2 | inline | CI pending | this commit |

## Log

**L1 — Owner request (verbatim).** "Pues arregla ambas. Además de lo que se ha subido a main creo que hay que subir de versión a los paquetes nuget lo mismo con estas 2"

**L2 — Decision.** PRs #98 and #99 fix existing behavior without public API changes. PR #103 adds opt-in public API. Increment PATCH, PATCH and MINOR respectively. Keep the published baselines unchanged and place the existing Unreleased entries under the matching dated version headings. No versions for CI-only PRs #100 and #101; PRs #102 and #104 are addressed independently.

**L3 — Evidence.** Checked the per-package declarations and changelog entries against the merged main commit and the durable independent SemVer specification. No releases have been triggered.
