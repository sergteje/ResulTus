# Packed NuGet consumer integration gate — RT-013

**Objective.** Verify every candidate ResulTus NuGet package as a consumer installs it, and
publish only the candidate bytes verified by this gate.
**Branch.** `ci/packed-consumer-validation`.
**Delivery strategy.** One independently reviewable PR, reusable feed artifact for #91.
**Test runner.** GitHub Actions packed-consumers job on Linux x64; no production release.

## Specs

**S1** — Owner request: "Pues haz esas 2 issues también". Issue #96: pack all 25 source
projects to an isolated local feed; use PackageReference only and exact candidate versions.
**S2** — Same request, #96: build/run representative consumer code for all packages, including
DI, integrations, source-generated APIs and analyzer discovery.
**S3** — Same request, #96: verify restore uses the actual local candidate bytes, preserve
diagnostics and publish/run the existing metadata-bound trimmed/Native AOT consumer.
**S4** — Same request, #96: run package consumer smoke in CI and before publication; release
selects the exact immutable tested artifact rather than repacking. The SDK matrix (#91)
is separate and reuses the candidate feed.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S3 | inline | implemented | this commit |
| T2 | S2, S3 | inline | implemented, awaiting execution | this commit |
| T3 | S4 | inline | implemented, awaiting CI | this commit |

## Log

**L1 — Owner request (verbatim).** "Pues haz esas 2 issues también"

**L2 — Decision.** Use one independent runtime fixture across all supported runtime TFMs,
a small negative analyzer build, and the already executable AOT sample copied outside its
project-reference source tree. Test the five generators by calling their generated APIs. Use
strict package source mapping, a fresh global package cache and exact byte comparison. Check
ordinary production project dependencies in every package's nuspec target group, including an
explicit negative guard test, so omnibus references cannot mask missing metadata. Private package
references must not leak, while external dependency pruning remains NuGet's per-framework
decision. Upload
the validated feed once; release selects its tagged package/symbols without repack, and the
separate compiler compatibility matrix can download the same feed by immutable artifact ID.

**L3 — Evidence.** Repository versions and public READMEs/API surface reviewed. Initial CI
successfully packed all packages, restored their exact bytes and built the net8 consumer. It
identified two RESULT009 diagnostics and a raw HTTP transport-result misuse in the fixture;
use generated error factories and the documented response-to-result status conversion instead.
The initial dependency guard also treated SDK-pruned external dependencies as required edges;
check production project edges and private dependency leaks instead.

**L4 — Owner correction (verbatim).** "Los packed-consumers , no los podías haber hecho en c#???"
Migrate the feed, consumer creation, manifest guard and orchestration to one dependency-free C#
console tool (net8.0, independently built under SDK11), retaining the C# fixtures and exact
package/restore checks. Upload the tool binaries separately for the distinct SDK matrix.
No tag or published package is created by verification; the C# migration awaits CI.
