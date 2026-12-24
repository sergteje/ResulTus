# Package agent skills
Branch: `feat/package-agent-skills` from `main` (`39b6c9d`) plus spec commit `48d0521`; delivery: `ask-on-risk` (forecast: ~2,500 authored lines, 25 skills plus tooling excluded from generated text; exceeds the 400-line heuristic because the plan requires all 25 package skills and their gate).
Runner: `dotnet test ResulTus.slnx -c Release`; focused `dotnet run --project scripts/SkillGate`.

## Specs

- **S1** — `odd/specs/package-skills.md`, PS-1–PS-6: "Every ResulTus package (all 25 current packages) MUST include at least one consumer-facing skill at the package root under `skills/<skill-name>/SKILL.md`." Folders live at `src/<Package>/skills/<skill-name>/`; one central `Directory.Build.targets` pack item; unique lowercase-hyphen names; required Agent Skills frontmatter and repository structure; consumer-facing/self-contained, plain instructions only.
- **S2** — PS-10–PS-11: "Add `scripts/SkillGate` (or equivalent test) that validates all 25 package skill mappings: package presence, folder/name match, allowed name pattern, frontmatter completeness, quoted single-line description limits, self-contained references and no repository-only paths." "Extend snippet verification so C# fences in packaged skills compile against the real projects, or mark non-compiling illustrations as `text` fences."
- **S3** — PS-12: "Verify packed `.nupkg` artifacts contain `skills/<skill-name>/SKILL.md` (and optional `references/`/`assets/`), both locally for all 25 packages and in the `Release` workflow before publishing."
- **S4** — PS-13: "Root `README.md`, `README.es.md` and package docs explain the explicit opt-in: `dotnet tool install -g dotnet-package-skills --prerelease` then `dotnet-package-skills install`, noting that restore alone only leaves skills in the NuGet global packages cache and that a manual copy to `.agents/skills` is a fallback."
- **S5** — Content mapping table: the 25 package/skill pairs named in the specification, with accurate consumer guidance for each package's current public surface (including Contracts 1.0.0 fluent validation and Testing 1.9.0).
- **S6** — Delivery slices and release wave: build the plumbing, the three skill batches, inspect packed artifacts and publish one tag per package one at a time when the owner instructs delivery; package versions bump per the updated slice plan and changelogs stay accurate.

## Tasks

- T1 | S1, S2, S3, S4 (plumbing) | inline; no writer trigger | done; `Directory.Build.targets`, `SkillGate`, SnippetGate extension, release verification, local pack script, opt-in docs | `b75ea48`
- T2 | S5 (core and validation: 9 skills) | inline | done | `6971eb7`
- T3 | S5 (integration and testing: 7 skills) | inline | done | `99f8228`
- T4 | S5 (remaining families: 9 skills) | inline | done | `8dda03a`
- T5 | S6 (release wave prep) | inline, depends on T1–T4 | done; 25 versions/changelogs bumped, packs inspected and published | `ba23a90`
- T6 | S1–S6 final gates | inline, depends on T5 | done; PR #81 merged `c44b4d2`, 25 release workflows succeeded, baseline follow-up in progress | pending commit

## Log

- L1 — Primero el agent skills de los paquetes
- L2 — Recovered durable spec from local `docs/package-skills-spec` (`f38e8ef`) via cherry-pick `48d0521`; updated it for Contracts 1.0.0 and current package versions before implementation.
- L3 — Ah y revisa que doc Pages ha fallado — verified Docs pages run 51600005754 failed with the known `No artifacts named "github-pages"` race; recovered with a fresh `Docs pages` workflow dispatch run 51603685594, which passed all steps.
- L4 — Gates observed: `dotnet run --project scripts/SkillGate -c Release` -> 25 packages, 25 skills valid; `dotnet run --project scripts/SnippetGate -c Release` -> 42 documents, 247 blocks compiled; `powershell -NoProfile -File scripts/verify-package-skills.ps1` -> 25 packages contain their skills files; `dotnet build ResulTus.slnx -c Release` 0 warnings/0 errors; `dotnet test ResulTus.slnx -c Release --no-build` exit 0.
- L5 — Release-wave bump plan applied locally: minor bumps for 1.x packages (`ResulTus.Contracts*` 1.1.0, `ResulTus.Testing` 1.10.0, etc.), `Workflow`/`Union*` 0.2.0, `Mapper`/`Resilience*` baselines moved to 1.0.0; changelogs record the skill file.
- L6 — PR #81 merged at `c44b4d2`; all checks passed. Published 25 release tags one at a time (`ResulTus-v1.8.0` through `ResulTus.Union.SourceGenerators-v0.2.0`); `ResulTus.Diagnostics-v1.10.0` first run hit a flaky allocation test on net10 (`Send_WithAStructRequest_ShouldAllocateNothing`), rerun succeeded; all 25 Release workflows completed success including the packaged-skills verification step.
- L7 — Follow-up baseline commit moves 20 existing `PackageValidationBaselineVersion` values to the newly released versions per `odd/specs/versioning.md`; NuGet indexing is awaited before CI checks.
