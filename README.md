# ResulTus

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/branding/logo-dark.png">
  <img src="assets/branding/logo-light.png" alt="ResulTus - Make every result count." width="540">
</picture>

[![CI](https://github.com/sergteje/ResulTus/actions/workflows/ci.yml/badge.svg?branch=main&label=CI)](https://github.com/sergteje/ResulTus/actions/workflows/ci.yml)
[![Docs](https://github.com/sergteje/ResulTus/actions/workflows/docs-pages.yml/badge.svg?branch=main&label=docs)](https://sergteje.github.io/ResulTus/)
[![License](https://img.shields.io/github/license/sergteje/ResulTus?label=license)](https://github.com/sergteje/ResulTus/blob/main/LICENSE)
[![.NET 8–11](https://img.shields.io/badge/.NET-8%20%7C%209%20%7C%2010%20%7C%2011-512BD4)](docs/compiler-compatibility.md)
[![25 packages](https://img.shields.io/badge/NuGet%20packages-25-004880)](https://www.nuget.org/profiles/sergteje)
[![Native AOT samples — CI verified](https://img.shields.io/badge/Native%20AOT%20samples-CI%20verified-2E7D32)](https://github.com/sergteje/ResulTus/actions/runs/52021568523)
[![Compiler .NET SDK 11](https://img.shields.io/badge/Compiler%20SDK-.NET%2011-512BD4)](docs/compiler-compatibility.md)

[![GitHub stars](https://img.shields.io/github/stars/sergteje/ResulTus?style=flat)](https://github.com/sergteje/ResulTus/stargazers)
[![Core NuGet](https://img.shields.io/nuget/v/ResulTus?label=core%20NuGet)](https://www.nuget.org/packages/ResulTus)
[![Core downloads](https://img.shields.io/nuget/dt/ResulTus?label=core%20downloads)](https://www.nuget.org/packages/ResulTus)

**English** · [Español](README.es.md)

## A modular functional programming and Railway Oriented Programming ecosystem for .NET

**Represent expected failures as values. Compose the success path. Handle failure explicitly.**

ResulTus is more than a `Result` type: it is a collection of 25 independently installable NuGet packages for building functional application flows, with optional integrations, compile-time code generation and tooling. Start with the small core and composition operators; add only the capabilities your application needs.

- **Functional foundation:** strongly typed results and errors, synchronous/asynchronous composition, unions and collections.
- **Application building blocks:** validation, generated mapping, mediator pipelines and compensating workflows.
- **Boundaries:** HTTP responses, ProblemDetails, resilience, serialization, observability and test assertions.
- **Compiler support:** optional analyzers and generators for diagnostics and compile-time implementations.

[Explore the documentation](https://sergteje.github.io/ResulTus/) · [All packages on NuGet](https://www.nuget.org/profiles/sergteje) · [Published releases](https://github.com/sergteje/ResulTus/releases) · [Package catalog](#packages)

## Quick start

From an existing .NET project (runtime targets .NET 8–11):

```bash
dotnet add package ResulTus
dotnet add package ResulTus.Extensions
```

### Compose an expected result in 30 seconds

```csharp
using ResulTus;
using ResulTus.Extensions;

Result<int> quantity = int.TryParse("42", out var count)
    ? Result<int>.Success(count)
    : Result<int>.Failure(Error.Validation("NOT_A_NUMBER"));

string message = quantity
    .Ensure(n => n > 0, Error.Validation("NOT_POSITIVE"))
    .Map(n => $"Quantity: {n}")
    .Match(onSuccess: value => value, onFailure: error => error.Code);
// "Quantity: 42"
```

`Ensure` and `Map` run on the success path; an existing failure is preserved. `Match` makes both outcomes explicit. The three tiers are `Result` (no value), `Result<T>` (value with shared `Error`) and `Result<TSuccess, TError>` (value with a typed error). Expected failure is not an exception.

### Compose a nullable success with asynchronous work

```csharp
using System.Threading.Tasks;
using ResulTus;
using ResulTus.Extensions;

Result<string?> lookup = Result<string?>.Success(" Ada ");

Result<string> name = await lookup
    .RequireValue(() => Error.NotFound("USER_NOT_FOUND"))
    .Ensure(value => !string.IsNullOrWhiteSpace(value), Error.Validation("EMPTY_NAME"))
    .BindAsync((value, _) => ValueTask.FromResult(Result<string>.Success(value.Trim())));
```

A successful null is valid until the caller explicitly requires a value. `RequireValue` uses a lazy, caller-defined error for null; direct `BindAsync` chains an asynchronous result from a synchronous one without manually forwarding an existing failure. The completed `ValueTask` here keeps the example self-contained; a real service can supply an asynchronous operation instead.

### Capture and recover an asynchronous result

```csharp
using System.IO;
using System.Threading.Tasks;
using ResulTus;
using ResulTus.Extensions;

Result<string> settings = await Result.TryResultAsync<string>(
        async ct => Result<string>.Success(await File.ReadAllTextAsync("settings.txt", ct)),
        ex => ex is FileNotFoundException
            ? Error.NotFound("SETTINGS_NOT_FOUND")
            : Error.Unexpected("SETTINGS_READ_FAILED"))
    .RecoverResultAsync((error, _) => ValueTask.FromResult(
        error.Code == "SETTINGS_NOT_FOUND"
            ? Result<string>.Success("{}")
            : Result<string>.Failure(error)));
```

`TryResultAsync` captures the classified exception at an explicit boundary without creating `Result<Result<T>>`. `RecoverResultAsync` runs only on failure and can produce an alternate success or preserve a failure. Only a missing settings file gets a default in this example. Cancellation remains control flow: `OperationCanceledException` is propagated, not turned into a business failure.

See [functional operations](docs/functional-operations.md), including the exact Task/ValueTask and typed overloads, and [core concepts](docs/core-concepts.md) for default/null semantics. Do not use the result pattern to hide programming errors.

## Packages

All 25 packages below have published versions on [NuGet.org](https://www.nuget.org/profiles/sergteje). The header's dynamic NuGet version/download counters refer to the core `ResulTus` package only, not the whole ecosystem. Install any package separately using `dotnet add package <package-id>`; every package links to its focused README. They follow independent [SemVer lifecycles](odd/specs/versioning.md). Non-prerelease versions below 1.0 are still pre-1.0 APIs: minor releases may include breaking changes, as documented in that package's changelog.

### Functional foundations

| Package | NuGet | Purpose |
| --- | --- | --- |
| [`ResulTus`](src/ResulTus/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus) | Inline result types, shared or typed errors, flat async exception capture. |
| [`ResulTus.Extensions`](src/ResulTus.Extensions/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Extensions) | Railway composition, synchronous/asynchronous operators, LINQ, nullable narrowing and recovery. |
| [`ResulTus.Collections`](src/ResulTus.Collections/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Collections) | Result traversal and aggregation, bounded parallel processing and incremental batch reports. |
| [`ResulTus.Union`](src/ResulTus.Union/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Union) | Option, Either, Union, functional operators, Result interop and opt-in strict JSON. |
| [`ResulTus.Union.SourceGenerators`](src/ResulTus.Union.SourceGenerators/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Union.SourceGenerators) | Compile-time discriminated unions, including supported generic and nested shapes. |
| [`ResulTus.Serialization`](src/ResulTus.Serialization/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Serialization) | System.Text.Json converters, stable result wire shape and explicit strict Error reading. |

### Application composition

| Package | NuGet | Purpose |
| --- | --- | --- |
| [`ResulTus.Mediator`](src/ResulTus.Mediator/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Mediator) | Result-friendly ValueTask dispatch, module selection, request/streaming pipelines and notification contracts. |
| [`ResulTus.Mediator.SourceGenerators`](src/ResulTus.Mediator.SourceGenerators/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Mediator.SourceGenerators) | Generates mediator dispatch, pipeline composition and DI registration at compile time. |
| [`ResulTus.Mapper`](src/ResulTus.Mapper/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Mapper) | Mapping declarations, map/update/projection and opt-in strict source/target member policies. |
| [`ResulTus.Mapper.SourceGenerators`](src/ResulTus.Mapper.SourceGenerators/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Mapper.SourceGenerators) | Incremental generated mapping, collections, nested members, converters and diagnostics. |
| [`ResulTus.Workflow`](src/ResulTus.Workflow/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Workflow) | In-process sequential workflows, branching, reusable subworkflows and reverse-order compensation. |

### Validation and contracts

| Package | NuGet | Purpose |
| --- | --- | --- |
| [`ResulTus.Validation`](src/ResulTus.Validation/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Validation) | Structured validation issues/reports and DataAnnotations selection. |
| [`ResulTus.Validation.FluentValidation`](src/ResulTus.Validation.FluentValidation/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Validation.FluentValidation) | Optional FluentValidation adapter with selectable rules and per-call contexts. |
| [`ResulTus.Contracts`](src/ResulTus.Contracts/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Contracts) | Fluent and declarative contracts, custom/async rules, nested and collection validation. |
| [`ResulTus.Contracts.SourceGenerators`](src/ResulTus.Contracts.SourceGenerators/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Contracts.SourceGenerators) | Generates validators and diagnostics, including supported top-level generic contracts. |
| [`ResulTus.Contracts.Mediator`](src/ResulTus.Contracts.Mediator/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Contracts.Mediator) | Optional contract-validation pipeline behavior and DI integration. |

### HTTP and resilience

| Package | NuGet | Purpose |
| --- | --- | --- |
| [`ResulTus.AspNetCore`](src/ResulTus.AspNetCore/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.AspNetCore) | Result-to-HTTP conversion, RFC 9457 ProblemDetails, explicit pagination DTOs and endpoint metadata. |
| [`ResulTus.HttpClient`](src/ResulTus.HttpClient/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.HttpClient) | Typed transport/HTTP failures, JSON handling and bounded streaming downloads; no implicit retries. |
| [`ResulTus.Resilience`](src/ResulTus.Resilience/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Resilience) | Retry/backoff, timeout, circuit breaker, hedging, rate limiting and telemetry over Result outcomes. |
| [`ResulTus.Resilience.DependencyInjection`](src/ResulTus.Resilience.DependencyInjection/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Resilience.DependencyInjection) | Optional registration of default and named/keyed resilience policies. |

### Observability and developer tools

| Package | NuGet | Purpose |
| --- | --- | --- |
| [`ResulTus.Logging`](src/ResulTus.Logging/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Logging) | Structured ILogger outcome fields and opt-in message suppression. |
| [`ResulTus.Diagnostics`](src/ResulTus.Diagnostics/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Diagnostics) | Opt-in Activity/DiagnosticListener instrumentation and measurements. |
| [`ResulTus.Analyzers`](src/ResulTus.Analyzers/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Analyzers) | Nine Roslyn diagnostics for result misuse and composition mistakes. |
| [`ResulTus.SourceGenerators`](src/ResulTus.SourceGenerators/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.SourceGenerators) | Compile-time error factories and error-code constants with diagnostics. |
| [`ResulTus.Testing`](src/ResulTus.Testing/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Testing) | Framework-agnostic result and contract-validation assertions. |

## The contract

- Core non-materializing operations are governed by a strict **0 B allocation rule** on both paths. The recorded construction benchmark measures [0 B for success and failure](docs/performance.md#allocation--measured-2026-10-29), including failure with a distinct supplied message. This does not imply zero allocation for an entire application, message creation, delegates, I/O or materializing operators.
- Inline layout is a measured design trade-off: `Error` is 24 B, `Result<int>` is 32 B, and the measured generic tier is 13 B with a reference-free error ([layout decision](docs/performance.md#42-struct-size-is-a-design-problem-not-a-match-problem--resolved-2026-10-28), [generic-tier measurement](docs/performance.md#45-generic-tier--packed-13-b-versus-aligned-16-b-measured-2026-10-29)).
- The result value is accessed through `Match`, `TryGetValue` and the explicit fallback methods, not a naked `Value` property. Optional [analyzers](src/ResulTus.Analyzers/README.md) report incorrect or ignored results at compile time; optional [source generators](src/ResulTus.SourceGenerators/README.md) create error factories and constants.
- Integrations are optional. The core stays independent of HTTP, DI, logging, ORM and resilience policies.

## Benchmarks

The [performance charter](docs/performance.md) is the source of truth for measured rows, benchmark configuration, dates and comparison methodology. It reports trade-offs as well as wins, including the default tier's inline size and array-traversal costs. See the [design decision on result size](docs/decisions/001-result-struct-size.md); there is no blanket speed or allocation claim for the ecosystem.

## Runtime compatibility

- Runtime libraries target `net8.0`, `net9.0`, `net10.0` and `net11.0`.
- The six compiler packages target `netstandard2.0` and require Roslyn 5.12 or later (supported stock .NET 11 SDK, `11.0.x`). Older stock SDKs (8, 9 and 10) do not select those versioned analyzer assets. The application can still target .NET 8–10 using SDK 11. See the [verified compiler matrix](docs/compiler-compatibility.md).
- CI publishes and executes a trimmed sample on Windows and Native AOT samples on Windows and Linux, exercising the supported paths ([example run](https://github.com/sergteje/ResulTus/actions/runs/52021568523)). For AOT JSON use the explicit `JsonTypeInfo<T>` converter surface and source-generated metadata; the factory-based registration is the convenience path for non-AOT apps. See [serialization](docs/serialization.md). This is evidence for exercised routes, not every possible application or integration.

## Guides

Read the focused guides online in the [documentation site](https://sergteje.github.io/ResulTus/), or start here:

- **Foundations:** [Getting started](docs/getting-started.md) · [Core concepts](docs/core-concepts.md) · [Functional operations](docs/functional-operations.md) · [Collections](docs/collections.md) · [Error handling](docs/error-handling.md) · [Serialization](docs/serialization.md) · [Unions and options](docs/union.md)
- **Application composition:** [Mapping](docs/mapper.md) · [Mediator](docs/mediator.md) · [Validation contracts](docs/contracts.md) · [Workflows](docs/workflow.md)
- **Integration and observability:** [HTTP client](docs/httpclient.md) · [Resilience](docs/resilience.md) · [Observability](docs/observability.md)
- **Quality and performance:** [Testing](docs/testing.md) · [Performance](docs/performance.md)

## Agent skills

Every package includes a consumer-facing skill under `skills/<skill-name>/SKILL.md` in the NuGet archive. Restore alone leaves it in the package cache; install matching skills explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

The tool scans direct references and copies relevant skills to `.agents/skills/`. If the prerelease tool is unavailable, copy `~/.nuget/packages/<package-id>/<version>/skills/<skill-name>` to `.agents/skills/<skill-name>` manually. See [package agent skills](docs/package-skills.md).

## Contributing

Read [CONTRIBUTING.md](CONTRIBUTING.md) for the SDK 11 and .NET 10 runtime prerequisites, ODD workflow, allocation/coverage policies, tests, documentation and commit conventions. The [evolution roadmap](EVOLUTION.md) records work and verified releases; proposals are not shipped promises.

## License

[MIT](LICENSE) · Source: [sergteje/ResulTus](https://github.com/sergteje/ResulTus).
