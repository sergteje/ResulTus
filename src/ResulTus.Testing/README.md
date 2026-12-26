# ResulTus.Testing — result assertions for tests

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Testing?label=nuget)](https://www.nuget.org/packages/ResulTus.Testing)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Testing?label=downloads)](https://www.nuget.org/packages/ResulTus.Testing)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-dark.png">
  <img src="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-light.png" alt="ResulTus - Make every result count." width="420">
</picture>

This package adds assertion helpers for the three [ResulTus](https://github.com/sergteje/ResulTus)
result shapes, for use in test code. It references no test framework and no assertion library, so
the same helpers work under xUnit, NUnit, MSTest or plain console code. Each helper asserts one
state and returns the payload the test usually wants next, so a test continues without a cast or a
second call.

## Install

```bash
dotnet add package ResulTus.Testing
```

## Dependencies

[`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
types and `Error` — and [`ResulTus.Contracts`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Contracts/README.md)
for the contract validation assertions. It adds no test-framework or assertion-library reference.

## What you get

`ResultAssertions` exposes one pair of helpers per tier, and `ResultAssertionException` is the
failure they throw:

| Tier | `ShouldSucceed()` returns | `ShouldFail()` returns |
| --- | --- | --- |
| `Result` | the same `Result` | the `Error` |
| `Result<T>` | the success value `T` | the `Error` |
| `Result<TSuccess, TError>` | the success value `TSuccess` | the typed error `TError` |

```csharp
using ResulTus;
using ResulTus.Testing;

Result<int> ok = Result<int>.Success(42);
int value = ok.ShouldSucceed();                                // 42

Result<int> failed = Result<int>.Failure(Error.Validation("NOT_A_NUMBER"));
Error error = failed.ShouldFail();                             // the NOT_A_NUMBER error

Result saved = Result.Success();
_ = saved.ShouldSucceed();                                     // successful unit result

Error conflict = Result.Failure(Error.Conflict("LOCKED")).ShouldFail();

Result<int, string> missing = Result<int, string>.Failure("NOT_FOUND");
string typedError = missing.ShouldFail();                      // "NOT_FOUND"
```

An assertion that does not hold throws `ResultAssertionException`, whose message names the actual
error; every test framework reports an unhandled exception as a failure. The exception derives from
`Exception` directly, which is what keeps the package framework-agnostic.

Two message rules are deliberate. For the unit and `Result<T>` tiers the failure message states the
error's type, code and message. For the typed tier the message prints the error value's
`ToString()`. A success value is never written into a message: it is data the test did not choose
to print.

## Awaiting the result

Every tier also has `ShouldSucceedAsync` and `ShouldFailAsync` over a `Task<Result<...>>` and a
`ValueTask<Result<...>>` receiver. Each awaits its receiver once and applies the same assertion,
returning the same payload, so a handler test asserts the awaited result directly:

| Tier | `ShouldSucceedAsync()` returns | `ShouldFailAsync()` returns |
| --- | --- | --- |
| `Result` | the awaited `Result` | the `Error` |
| `Result<T>` | the success value `T` | the `Error` |
| `Result<TSuccess, TError>` | the success value `TSuccess` | the typed error `TError` |

```csharp
using ResulTus;
using ResulTus.Testing;

ValueTask<Result<int, string>> pending = new(Result<int, string>.Success(42));
int value = await pending.ShouldSucceedAsync();                // 42

Task<Result> saved = Task.FromResult(Result.Failure(Error.Conflict("LOCKED")));
Error conflict = await saved.ShouldFailAsync();                // the LOCKED error
```

A `null` `Task` receiver throws `ArgumentNullException`; a faulted or cancelled receiver propagates
its own exception instead of becoming an assertion failure, and a `ValueTask` receiver cannot be
null.

The typed tier's failure message can be rendered by a describer. `ShouldSucceed(result, describe)`
and the same overload on awaited receivers replace the default `ToString()` rendering of the typed
error; the describer never runs on success:

```csharp
public sealed record ApiError(int Code, string Message);
```

```csharp
using ResulTus;
using ResulTus.Testing;

Result<int, ApiError> failed = Result<int, ApiError>.Failure(new ApiError(404, "missing"));
_ = failed.ShouldSucceed(error => $"{error.Code} ({error.Message})");
```

## Contract validation assertions

For `ResulTus.Contracts` validators, `TestValidate` and `TestValidateAsync` wrap
`Result<T, ValidationErrors>` in a `ContractTestResult<T>` with field assertions:

```csharp
using ResulTus.Contracts;

public sealed class FluentTestingModel
{
    public string? Name { get; set; }
}

public sealed class FluentTestingModelValidator : ContractValidator<FluentTestingModel>
{
    public FluentTestingModelValidator() => RuleFor(x => x.Name).NotEmpty();
}
```

```csharp
using ResulTus.Testing;

var validation = new FluentTestingModelValidator().TestValidate(new FluentTestingModel { Name = "" });
validation.ShouldHaveValidationErrorFor(x => x.Name)
    .WithMessage("'Name' must not be empty.")
    .WithErrorCode("Contract.NotEmpty");
```

`ShouldNotHaveValidationErrorFor`, `ShouldHaveAnyValidationError` and
`ShouldNotHaveAnyValidationError` complete the set. A failed assertion throws
`ContractValidationAssertionException`.

## Indexed results and validation reports

`ShouldFailAt` asserts a failed entry in an ordered result list and returns its original error, including a null typed error. Its async counterpart awaits a task producing the list. The index is zero-based;
convert it explicitly when displaying one-based import row numbers.

`ShouldHaveIncident` matches a validation report's exact, case-sensitive field path and code,
including an empty object-level path or null code, and returns matching incidents in their original
order including duplicates. `ShouldHaveIncidentAsync` awaits a report task. Cancellation and faults
from either task propagate to the caller.

## Related packages

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — required
  dependency: the result types these helpers assert on.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Full documentation on GitHub](https://github.com/sergteje/ResulTus#readme) — contract, guides,
  benchmarks.
- Guides: [testing](https://github.com/sergteje/ResulTus/blob/main/docs/testing.md),
  [core concepts](https://github.com/sergteje/ResulTus/blob/main/docs/core-concepts.md),
  [error handling](https://github.com/sergteje/ResulTus/blob/main/docs/error-handling.md).

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
