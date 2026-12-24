# Package agent skills

Every ResulTus NuGet package ships a consumer-facing agent skill at `skills/<skill-name>/SKILL.md`
inside the package. The skill explains the package's contract, hard rules, decision gates and
usage patterns so an AI coding agent can use the package correctly without guessing.

## Install a package skill (explicit opt-in)

A normal `dotnet restore` only places the skill under the NuGet global packages cache
(`~/.nuget/packages/<package-id>/<version>/skills/`); it does **not** install anything into a
project's agent skills directory. Install skills explicitly after restoring the packages:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Run `dotnet-package-skills install` from the project directory. It scans the project's direct
package references and copies the matching skills into `.agents/skills/` with a manifest entry.
Because the scan uses direct references, each ResulTus package carries its own skill rather than
relying on a transitive family package.

## Manual copy fallback

If the prerelease tool is unavailable, locate the restored package and copy the skill folder into
`.agents/skills/`:

```bash
dotnet nuget locals global-packages --list
# then copy:
# ~/.nuget/packages/resultus.contracts/<version>/skills/resultus-contracts
#   -> <your-project>/.agents/skills/resultus-contracts
```

Keep `SKILL.md` and any sibling `references/` or `assets/` files together; the skill is
self-contained inside its folder.

## Available package skills

| Package | Skill folder |
| --- | --- |
| `ResulTus` | `resultus` |
| `ResulTus.Extensions` | `resultus-extensions` |
| `ResulTus.Collections` | `resultus-collections` |
| `ResulTus.Serialization` | `resultus-serialization` |
| `ResulTus.Validation` | `resultus-validation` |
| `ResulTus.Validation.FluentValidation` | `resultus-validation-fluentvalidation` |
| `ResulTus.Contracts` | `resultus-contracts` |
| `ResulTus.Contracts.SourceGenerators` | `resultus-contracts-source-generators` |
| `ResulTus.Contracts.Mediator` | `resultus-contracts-mediator` |
| `ResulTus.AspNetCore` | `resultus-aspnetcore` |
| `ResulTus.HttpClient` | `resultus-httpclient` |
| `ResulTus.Logging` | `resultus-logging` |
| `ResulTus.Diagnostics` | `resultus-diagnostics` |
| `ResulTus.Testing` | `resultus-testing` |
| `ResulTus.Mediator` | `resultus-mediator` |
| `ResulTus.Mediator.SourceGenerators` | `resultus-mediator-source-generators` |
| `ResulTus.Resilience` | `resultus-resilience` |
| `ResulTus.Resilience.DependencyInjection` | `resultus-resilience-dependencyinjection` |
| `ResulTus.Mapper` | `resultus-mapper` |
| `ResulTus.Mapper.SourceGenerators` | `resultus-mapper-source-generators` |
| `ResulTus.SourceGenerators` | `resultus-source-generators` |
| `ResulTus.Analyzers` | `resultus-analyzers` |
| `ResulTus.Workflow` | `resultus-workflow` |
| `ResulTus.Union` | `resultus-union` |
| `ResulTus.Union.SourceGenerators` | `resultus-union-source-generators` |
