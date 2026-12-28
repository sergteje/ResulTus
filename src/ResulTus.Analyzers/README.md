# ResulTus.Analyzers — build-time result diagnostics

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Analyzers?label=nuget)](https://www.nuget.org/packages/ResulTus.Analyzers)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Analyzers?label=downloads)](https://www.nuget.org/packages/ResulTus.Analyzers)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-dark.png">
  <img src="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-light.png" alt="ResulTus - Make every result count." width="420">
</picture>

This package ships ten Roslyn analyzers that turn [ResulTus](https://github.com/sergteje/ResulTus)
misuse into build-time diagnostics instead of a runtime surprise. The ids `RESULT001` through
`RESULT010` are part of the public contract, so a rule is suppressed or escalated by id, not by
toggling the package.

## Install

```bash
dotnet add package ResulTus.Analyzers
```

## Dependencies

None at runtime. The package is standalone: `ResulTus` does not reference it, so adding `ResulTus`
alone does not bring the rules — add this package explicitly. Its reference to the Roslyn API
(`Microsoft.CodeAnalysis.CSharp`) is private, so nothing is added to your package graph. The pack
includes `build/ResulTus.Analyzers.globalconfig`, which records the shipped default severities.

Compiler compatibility is separate from application runtime compatibility. This package is built
against Roslyn 5.12.0 and ships `analyzers/dotnet/roslyn5.12/cs/` assets. Use the .NET 11 SDK
(`11.0.x`, Roslyn 5.12 or later) for a supported build, even if your project targets .NET 8–10.
Stock .NET 8, 9 and 10 SDK compilers are not supported for these assets: the compiler may skip
them, resulting in missing source or diagnostics. A custom compiler or Visual Studio configuration
is outside the verified SDK matrix. See the [compiler compatibility guide](https://github.com/sergteje/ResulTus/blob/main/docs/compiler-compatibility.md).

## What you get

| Id | Title | Severity | What it reports |
| --- | --- | --- | --- |
| `RESULT001` | Result is ignored | Warning | A result produced as an expression statement and then dropped, so its outcome is never read. Assigning it, discarding it with `_ =`, returning it, or passing it to another call are all deliberate and do not report. The official `ResulTus.Testing.ShouldSucceed` unit assertion also checks the outcome. An awaited statement is `RESULT008`'s shape and is not reported here. |
| `RESULT002` | Outcome is not checked | Warning | A `GetValueOrDefault()` read with no argument whose receiver is never checked — by `IsSuccess`, `IsFailure`, `TryGetValue`, `Match`, `GetValueOr` or `Deconstruct` — anywhere in the enclosing member. |
| `RESULT003` | Deconstruction discards the error | Warning | A result deconstruction whose last element is a discard (`_`). Every result tier puts the error last, so discarding it loses the failure. |
| `RESULT004` | Bind is a Map | Info | A `Bind` whose lambda only wraps the value back in `Success`, which is what `Map` already does. |
| `RESULT005` | Result nested in a Result | Warning | A `ToResult()` call on a receiver that is already a result, producing a result wrapped inside another. |
| `RESULT006` | Ensure predicate is constant | Warning | An `Ensure` guard whose predicate is a lambda returning a constant `true` or `false`, so it cannot depend on the guarded value. |
| `RESULT007` | Async result is not awaited | Warning | A `Task<Result<...>>` or `ValueTask<Result<...>>` produced as an expression statement and then dropped, so nothing observes the outcome and an exception inside it becomes an unobserved task exception. Assigning the task, discarding it with `_ =`, awaiting it, returning it, or passing it to another call are all deliberate and do not report. |
| `RESULT008` | Awaited result is discarded | Warning | An `await` used as a whole expression statement whose awaited value is a `Result`, so the failure is lost after the work is done. Assigning the awaited value, returning it, passing it as an argument, using it in a condition, or discarding it with `_ = await` do not report. Awaiting the official Testing `ShouldSucceedAsync` unit assertion also checks the outcome. |
| `RESULT009` | Error created inline | Warning | A direct consumer call to a code-carrying `ResulTus.Error` factory (`Failure`, `Validation`, `NotFound`, `Conflict`, `Unauthorized`, `Forbidden`, `Timeout`, `Cancelled`, `Unexpected`). Use a generated `[ResultErrors]` factory instead; `Error.FromException` and `Error.None` do not report. |
| `RESULT010` | Local result is not consumed | Info | A result-producing invocation or await initializes a local that is provably never read, or is overwritten by the immediately following assignment without reading the old value. Captured locals, explicit discards, guards, returns, argument reads and uncertain flow are excluded. |

`RESULT004` is `Info` because a redundant `Bind` is noise, not a lost outcome. `RESULT010` is
`Info` for conservative local-flow findings; consumers can explicitly escalate it. All other
rules are `Warning`.

```csharp
using ResulTus;
using ResulTus.Extensions;

public static class AnalyzerSamples
{
    public static void Dropped(Result<int> result)
    {
        result.Map(value => value + 1);                                       // RESULT001
    }

    public static int SilentDefault(Result<int> result)
        => result.GetValueOrDefault();                                        // RESULT002

    public static Result<string> RedundantBind(Result<int> result)
        => result.Bind(value => Result<string>.Success(value.ToString()));    // RESULT004

    public static Result<int> ConstantGuard(Result<int> result)
        => result.Ensure(_ => true, Error.Failure("NEVER"));                  // RESULT006
}
```

```csharp
using System;
using ResulTus;
using ResulTus.Extensions;

public static class AnalyzerSamplesDeconstructor
{
    public static void LostError(Result<int, string> result)
    {
        var (isSuccess, value, _) = result;                                   // RESULT003
        Console.WriteLine($"{isSuccess}: {value}");
    }

    public static Result<Result<int>> Nested(Result<int> result)
        => result.ToResult();                                                 // RESULT005
}
```

## RESULT004 code fix

A host with Roslyn C# Workspaces 5.12 or later can offer **Replace redundant Bind with Map**
and Fix All. It handles the canonical shared-error `Result<T>` value-to-value `Bind`
whose expression lambda (or single-return block) wraps an identity-typed value in
`Result<TOut>.Success`. It preserves the receiver, lambda, explicit generic arguments and
surviving trivia and rebinds the proposed call to the original ResulTus extension class
and types before offering a fix.

Conversions, competing Map overloads, unresolved calls, named arguments, directives,
unsupported result tiers, explicit lambda return types, calls nested in arguments or
quoted expression trees, and significant trivia/line breaks that would be removed remain
diagnostic-only. The fixer does not change diagnostic coverage or
severity, and never introduces a discard or swallows an error.

The same NuGet package includes a separate IDE code-fix assembly beside its compiler
analyzer asset. Workspaces and MEF are private build/test dependencies supplied by the
IDE host at use time, not runtime dependencies of a consumer. CI tests real Roslyn
workspace composition and fixes; the stock compiler matrix verifies asset selection and
no compiler load warnings. No particular Visual Studio installation is claimed verified.

## Configuring a rule

Severity is read from an analyzer config file, never from an MSBuild property. Override a rule per
project in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.RESULT004.severity = none
```

The same key with `warning`, `error` or `suggestion` escalates or downgrades a rule.

## Related packages

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
  types these analyzers inspect; this package does not depend on it.
- [`ResulTus.SourceGenerators`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.SourceGenerators/README.md)
  — the `[ErrorFactory]` generator and its `RESULTGEN001`-`RESULTGEN004` diagnostics.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Full documentation on GitHub](https://github.com/sergteje/ResulTus#readme) — contract, guides,
  benchmarks.
- Guides: [error handling](https://github.com/sergteje/ResulTus/blob/main/docs/error-handling.md),
  [core concepts](https://github.com/sergteje/ResulTus/blob/main/docs/core-concepts.md),
  [getting started](https://github.com/sergteje/ResulTus/blob/main/docs/getting-started.md).

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
