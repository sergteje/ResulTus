# Package agent skills Specification

## Purpose

Define how ResulTus ships consumer-facing agent skills inside its NuGet packages using the
`skills/<name>/SKILL.md` package convention announced by the .NET team (November 2026). Every
published package carries a concise, self-contained skill that teaches an AI agent how to use the
package correctly; restore alone does not install skills, so consumers opt in explicitly with
`dotnet-package-skills install` or by copying from the NuGet cache.

This is a durable specification. It was implemented after the Contracts 1.0.0 release, so
`ResulTus.Contracts` includes both the generated validators and the fluent validation contract.

## Packaging contract

| ID | Requirement |
|----|-------------|
| PS-1 | Every ResulTus package (all 25 current packages) MUST include at least one consumer-facing skill at the package root under `skills/<skill-name>/SKILL.md`. |
| PS-2 | Skill folders live in the repository at `src/<Package>/skills/<skill-name>/` and are packed by one central `Directory.Build.targets` item: `<None Include="skills/**/*" Pack="true" PackagePath="skills/%(RecursiveDir)%(Filename)%(Extension)" />` when the project has a `skills` directory. Tests/samples MUST NOT pack skills. |
| PS-3 | Skill names MUST be unique across packages, lowercase letters/numbers/hyphens only, match the folder name and the `SKILL.md` frontmatter `name`. Dotted package names map with hyphens (`ResulTus.Mapper.SourceGenerators` → `resultus-mapper-source-generators`). |
| PS-4 | Each `SKILL.md` MUST follow the Agent Skills frontmatter (`name`, one-line quoted `description` with trigger first, `license`, `metadata.author`, `metadata.version`) and the repository skill structure (Activation Contract, Hard Rules, Decision Gates, Execution Steps, Output Contract, References). |
| PS-5 | Package skills MUST be consumer-facing and self-contained: no links to repository-only paths, no internal release/CI/branch instructions, no dependence on files outside the skill folder (only relative references inside `references/`/`assets/` are allowed). |
| PS-6 | No executable scripts, secrets, internal machine paths or `allowed-tools` are included unless explicitly justified; skills are plain instructions and examples. |

## Content mapping

| Package | Skill name | Focus |
|---------|------------|-------|
| `ResulTus` | `resultus` | Core `Result`/`Error`/`ErrorType` behavior, allocation contract, optional access patterns |
| `ResulTus.Extensions` | `resultus-extensions` | Fluent operators, async parity, `Ensure`/`Recover`/`Bind` |
| `ResulTus.Collections` | `resultus-collections` | Sequence/traverse/partition helpers |
| `ResulTus.Serialization` | `resultus-serialization` | Strict JSON converters and AOT-friendly options |
| `ResulTus.Validation` | `resultus-validation` | `ValidationErrors`/`ValidationIssue`, DataAnnotations validation |
| `ResulTus.Validation.FluentValidation` | `resultus-validation-fluentvalidation` | Adapter usage, `Validate`/`ValidateAll`/async, field/message/code mapping |
| `ResulTus.Contracts` | `resultus-contracts` | `[Contract]` attributes, validators, custom/async/DI rules and the fluent `ContractValidator<T>` API |
| `ResulTus.Contracts.SourceGenerators` | `resultus-contracts-source-generators` | Generated validators, diagnostics `RESULTCONTRACT001`-`008` |
| `ResulTus.Contracts.Mediator` | `resultus-contracts-mediator` | `ContractValidationBehavior`, registration helpers and typed-result bridge |
| `ResulTus.AspNetCore` | `resultus-aspnetcore` | ProblemDetails, validation selector overloads, success shapes, MVC/Minimal API |
| `ResulTus.HttpClient` | `resultus-httpclient` | HTTP result extensions, `HttpClientError`/ProblemDetails conversion |
| `ResulTus.Logging` | `resultus-logging` | Structured log state and logging extensions |
| `ResulTus.Diagnostics` | `resultus-diagnostics` | `Measure*`, `ResultDiagnosticsOptions`, Activity tags/kind, metrics |
| `ResulTus.Testing` | `resultus-testing` | Result assertion helpers and async assertions |
| `ResulTus.Mediator` | `resultus-mediator` | Requests/handlers/behaviors/decorators, DI lifetimes, result pipeline |
| `ResulTus.Mediator.SourceGenerators` | `resultus-mediator-source-generators` | Generated dispatcher, constraints, diagnostics `RESULTMED001`-`004` |
| `ResulTus.Resilience` | `resultus-resilience` | Retry/timeout/circuit/hedge/rate policy, `OnRetry<TError>`, `ResilienceOptions` |
| `ResulTus.Resilience.DependencyInjection` | `resultus-resilience-dependencyinjection` | Default/named/per-request policy registration, options and configuration binding |
| `ResulTus.Mapper` | `resultus-mapper` | Attribute mapping, flattening/paths, dictionaries/sets, source paths and limits |
| `ResulTus.Mapper.SourceGenerators` | `resultus-mapper-source-generators` | Generated mappers, zero-reflection rules, diagnostics `RESULTMAP001`-`007` |
| `ResulTus.SourceGenerators` | `resultus-source-generators` | `[ErrorFactory]`/`[ResultErrors]`, code constants, diagnostics `RESULTGEN001`-`004` |
| `ResulTus.Analyzers` | `resultus-analyzers` | `RESULT001`-`RESULT009` rule catalog and suppression/strictness guidance |
| `ResulTus.Workflow` | `resultus-workflow` | Workflow states and `WorkflowError` results |
| `ResulTus.Union` | `resultus-union` | Union/Either/Option usage and serialization |
| `ResulTus.Union.SourceGenerators` | `resultus-union-source-generators` | Generated union cases and diagnostics |

## Tooling and verification

| ID | Requirement |
|----|-------------|
| PS-10 | Add `scripts/SkillGate` (or equivalent test) that validates all 25 package skill mappings: package presence, folder/name match, allowed name pattern, frontmatter completeness, quoted single-line description limits, self-contained references and no repository-only paths. |
| PS-11 | Extend snippet verification so C# fences in packaged skills compile against the real projects, or mark non-compiling illustrations as `text` fences. |
| PS-12 | Verify packed `.nupkg` artifacts contain `skills/<skill-name>/SKILL.md` (and optional `references/`/`assets/`), both locally for all 25 packages and in the `Release` workflow before publishing. |
| PS-13 | Root `README.md`, `README.es.md` and package docs explain the explicit opt-in: `dotnet tool install -g dotnet-package-skills --prerelease` then `dotnet-package-skills install`, noting that restore alone only leaves skills in the NuGet global packages cache and that a manual copy to `.agents/skills` is a fallback. |

## Delivery slices

| Slice | Scope |
|-------|-------|
| **PR 1 — plumbing** | `Directory.Build.targets` packing convention, `scripts/SkillGate`, snippet validation, `.nupkg` skills check, documentation of installation. |
| **PR 2 — core and validation** | 9 skills: Core, `ResulTus.Validation`/FluentValidation/Contracts family. |
| **PR 3 — integration and testing** | 7 skills: AspNetCore, HttpClient, Logging, Diagnostics, Testing, Mediator and Mediator.SourceGenerators. |
| **PR 4 — remaining families** | 9 skills: Resilience (2), Mapper (2), SourceGenerators/Analyzers (2), Workflow (1), Union (2). |
| **Release wave** | Bump all 25 package versions + changelogs, pack locally and inspect zip entries, publish with one tag per package pushed one at a time (GitHub Actions tag-push batching caveat). |

Bumps start from the versions published on 2026-12-24: minor for every stable 1.x package
(including `ResulTus.Contracts`/`.Mediator`/`.SourceGenerators` 1.0.0 → 1.1.0 and
`ResulTus.Testing` 1.9.0 → 1.10.0), while the pre-1.0 `ResulTus.Workflow` and
`ResulTus.Union*` packages go from 0.1.0 to 0.2.0. `Mapper` and `Resilience` baselines are
advanced to their released 1.0.0 line in the same release wave so package validation checks the
latest available version; `Testing` and `Contracts*` baselines already equal the published line.

## Risks

- `dotnet-package-skills` is prerelease; skills must remain useful when copied manually.
- The tool scans direct package references; skills must live in each package rather than relying on
  a transitive family package.
- Consumer skill content is public instructions; keep it accurate, minimal and free of internal
  repository details.

## Scenarios

#### Scenario: Consumer installs a package skill
- GIVEN a project references `ResulTus.Mapper` 1.1.0
- WHEN `dotnet-package-skills install` runs
- THEN `resultus-mapper` is copied into `.agents/skills/` with its `SKILL.md` and manifest entry

#### Scenario: Restore alone does not install the skill
- GIVEN a project restores `ResulTus.Mapper`
- WHEN nothing installs package skills
- THEN the files remain under `~/.nuget/packages/resul-tus.../skills/` and `.agents/skills/` is unchanged

#### Scenario: Package gate rejects a missing or misnamed skill
- GIVEN a package folder under `src/` with no `skills/<name>/SKILL.md` or a folder/name mismatch
- WHEN the skills gate runs
- THEN it fails naming the package and the violated requirement
