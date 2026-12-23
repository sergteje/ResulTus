# ResulTus.Mapper 1.0 closure

**Objective.** Close the Mapper line at 1.0: publish `ResulTus.Mapper` and
`ResulTus.Mapper.SourceGenerators` 1.0.0 after the flattening, dictionary/set, field/nullable,
enum/string and benchmark slices; exercise the new mapping features under trimming/Native AOT;
remove pre-1.0 wording from docs and record the release.
**Branch.** `chore/release-mapper-1.0.0`
**Delivery.** Independent SemVer: `ResulTus.Mapper` and `ResulTus.Mapper.SourceGenerators` 1.0.0
with tags `ResulTus.Mapper-v1.0.0` and `ResulTus.Mapper.SourceGenerators-v1.0.0`; owner approved
the M3 closure.
**Test runner.** `dotnet test ResulTus.slnx -c Release`.
## Specs

**S1 - Version and package validation.** Both Mapper packages move to `<Version>1.0.0</Version>`;
`ResulTus.Mapper` sets `PackageValidationBaselineVersion` to `0.1.0` (last published), while
`ResulTus.Mapper.SourceGenerators` keeps its analyzer packaging. Package changelogs move their
`[Unreleased]` content to `[1.0.0] - 2026-12-23`.

**S2 - AOT smoke coverage.** `samples/AotSmoke` exercises the 1.0 mapping surface under trimming
and Native AOT: flattening (`Customer.Name` → `CustomerName`), dictionary and set targets, enum →
string, public fields and nullable top-level source returning `null`; the smoke run asserts the
mapped results.

**S3 - Documentation and roadmap.** Mapper READMEs/docs lose pre-1.0 wording, attribute XML docs
say "member" where fields are supported, and `ECOSYSTEM.md` records Mapper 1.0.0 and the measured
benchmarks.

**S4 - Verification and release.** Release build 0 warnings/0 errors; full solution tests green;
SnippetGate 42 documents/241 blocks; DocFX 0/0; AOT smoke builds/runs; local `dotnet pack` produces
1.0.0 nupkg/snupkg for both packages; PR checks green, merge to main, push both tags and confirm
both Release workflows succeed.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S3 | inline | done | this commit |
| T2 | S2, S4 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-23).** "Sube y después M3" — upload/merge the Mapper slices and
then close Mapper at 1.0.

**L2 - Closure evidence (2026-12-23).** Slices M1.1–M2 merged via PRs #70–#74 (main `4f1c8d7`).
`ResulTus.Mapper` and `ResulTus.Mapper.SourceGenerators` move to `<Version>1.0.0</Version>` with
`ResulTus.Mapper` baseline `0.1.0`; package changelogs moved to `[1.0.0] - 2026-12-23`; AotSmoke now
maps flattening, dictionary/set, enum→string, public fields and nullable top-level source and
passed its assertions; READMEs/docs/ECOSYSTEM lose pre-1.0 wording. Verification: Release build 0
warnings/0 errors; full solution tests green (exit 0); SnippetGate 42 documents/241 blocks; DocFX 0
warnings/0 errors; local pack produced both 1.0.0 nupkg/snupkg; ApiCompat snapshots unchanged.
Release tags: `ResulTus.Mapper-v1.0.0` and `ResulTus.Mapper.SourceGenerators-v1.0.0`.
