# Compiler SDK compatibility for packed Roslyn packages

Objective: distinguish runtime TFMs from the supported stock compiler and verify all six compiler packages through actual NuGet consumers.
Branch: `test/compiler-sdk-compatibility-91`; delivery: documentation, isolated consumer fixture and CI matrix stacked on the local-feed gate (#96).
Test runner: GitHub Actions CI, job `compiler-consumers` on stock SDK 11 against net8–11 and stock SDK 8/9/10 against net8.

## Specs

Owner request: "Pues haz esas 2 issues también" — issue #91 (compiler compatibility).

- **S1** — Inspect the analyzer and all five generator package assets and establish the minimum compiler SDK independently of the runtime TFM.
- **S2** — Use exact locally packed NuGet packages, no project references; under SDK 11 record the selected compiler and analyzer paths, exercise all five generated APIs and observe an analyzer diagnostic on net8–11.
- **S3** — Prove that stock SDK 8, 9 and 10 do not select the versioned assets and that the expected generated API is missing; explain the unsupported compiler without breaking existing consumer builds with a new package-level error.
- **S4** — Share the exact packed feed from #96 and keep the English/Spanish runtime docs and individual package guides consistent.

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1, S3, S4 | inline | compiler contract documented | this commit |
| T2 | S2–S4 | CI | fixtures and matrix authored; exact CI results on PR | this commit |

## Log

### L1 — owner request (verbatim)

> Pues haz esas 2 issues también

### L2 — asset audit and design

All six projects target netstandard2.0 with Microsoft.CodeAnalysis.CSharp 5.12.0 (PrivateAssets=all)
and pack exactly one assembly under analyzers/dotnet/roslyn5.12/cs/. Runtime libraries support
net8–11, but the SDK used by the build is independently selected. Existing repo CI compiles all
runtime TFMs with SDK 11; this is not evidence that SDKs 8–10 can load the compiler packages.
The unsupported compiler path stays backward-compatible: the test verifies the compiler's
selection and documents the required upgrade rather than adding an error to package imports.

### L3 — verification

The shared local-feed job supplies the prebuilt C# orchestration tool and immutable package
artifacts to positive and negative consumer builds. The orchestration runs independently from
the stock compiler selected by each fixture. All evidence must come from the selected compiler's build and execution, not from project
references or published package fallback. The CI job reports each actual SDK/compiler version,
resolved analyzer paths and fixture outcome. No release or package publication is performed.
