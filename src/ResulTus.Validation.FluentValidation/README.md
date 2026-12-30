# ResulTus.Validation.FluentValidation — FluentValidation results

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Validation.FluentValidation?label=nuget)](https://www.nuget.org/packages/ResulTus.Validation.FluentValidation)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Validation.FluentValidation?label=downloads)](https://www.nuget.org/packages/ResulTus.Validation.FluentValidation)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-dark.png">
  <img src="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-light.png" alt="ResulTus - Make every result count." width="420">
</picture>

This package adapts [FluentValidation](https://www.nuget.org/packages/FluentValidation) to
[ResulTus](https://github.com/sergteje/ResulTus): `Validate` and `ValidateAsync` run an
`IValidator<T>` and return `Result<T, ValidationErrors>`, so every failure becomes one
[`ValidationIssue`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Validation/README.md)
carrying its property name, message and error code. `ValidateAll`, `ValidateAllAsync` and
`ValidateAllValueTaskAsync` run several validators and aggregate every issue in order.

## Install

```bash
dotnet add package ResulTus.Validation.FluentValidation
```

## Dependencies

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
  types and `Error`.
- [`ResulTus.Validation`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Validation/README.md)
  — `ValidationErrors` and `ValidationIssue`, the failure type both overloads return.
- [`FluentValidation`](https://www.nuget.org/packages/FluentValidation) — the validators this package
  runs. This is the only ResulTus assembly that references it, so a consumer using only
  DataAnnotations never takes it transitively.

## What you get

All methods are extension methods on `FluentValidationExtensions`:

| Method | Returns |
| --- | --- |
| `Validate<T>(this T instance, IValidator<T> validator)` | `Result<T, ValidationErrors>` |
| `ValidateAsync<T>(this T instance, IValidator<T> validator, CancellationToken cancellationToken = default)` | `Task<Result<T, ValidationErrors>>` |
| `ValidateAll<T>(this T instance, IEnumerable<IValidator<T>> validators)` | `Result<T, ValidationErrors>` |
| `ValidateAllAsync<T>(this T instance, IEnumerable<IValidator<T>> validators, CancellationToken cancellationToken = default)` | `Task<Result<T, ValidationErrors>>` |
| `ValidateAllValueTaskAsync<T>(this T instance, IEnumerable<IValidator<T>> validators, CancellationToken cancellationToken = default)` | `ValueTask<Result<T, ValidationErrors>>` |

```csharp
using FluentValidation;

public sealed class Customer
{
    public string? Name { get; set; }

    public int Age { get; set; }
}

public sealed class CustomerValidator : AbstractValidator<Customer>
{
    public CustomerValidator()
    {
        RuleFor(customer => customer.Name).NotEmpty().WithMessage("Name is required.");
        RuleFor(customer => customer.Age).GreaterThanOrEqualTo(18).WithMessage("Age must be 18 or older.");
    }
}
```

```csharp
using System;
using ResulTus;
using ResulTus.Validation;
using ResulTus.Validation.FluentValidation;

var (isSuccess, _, errors) = new Customer { Name = "", Age = 17 }.Validate(new CustomerValidator());

if (!isSuccess)
{
    foreach (ValidationIssue issue in errors!.Issues)
    {
        Console.WriteLine($"{issue.Field}: {issue.Message} ({issue.Code})");
    }
}
```

A valid instance comes back as a success carrying the same instance. A failed one carries a
`ValidationErrors` with one issue per FluentValidation failure, in the validator's order.

## Asynchronous rules

`Validate` throws `AsyncValidatorInvokedSynchronouslyException` when the validator contains
asynchronous rules; use `ValidateAsync` for those. It awaits the rules and forwards the caller's
`CancellationToken` to the validator.

```csharp
using ResulTus;
using ResulTus.Validation;
using ResulTus.Validation.FluentValidation;

Result<Customer, ValidationErrors> validated = await new Customer { Name = "Ada", Age = 36 }
    .ValidateAsync(new CustomerValidator());
```

Both single-validator methods throw `ArgumentNullException` for a `null` instance or a `null`
validator.

## Validating with several validators

`ValidateAll`, `ValidateAllAsync` and `ValidateAllValueTaskAsync` take an
`IEnumerable<IValidator<T>>`, run **every** validator even when an earlier one fails, and return
one `ValidationErrors` with the issues concatenated in validator order. Fields, messages, codes
and duplicates are preserved; an empty sequence succeeds carrying the same instance.

```csharp
using FluentValidation;

public sealed class CustomerAgeValidator : AbstractValidator<Customer>
{
    public CustomerAgeValidator()
    {
        RuleFor(customer => customer.Age)
            .InclusiveBetween(18, 120)
            .WithMessage("Age must be between 18 and 120.");
    }
}
```

```csharp
using ResulTus;
using ResulTus.Validation;
using ResulTus.Validation.FluentValidation;

IValidator<Customer>[] validators = [new CustomerValidator(), new CustomerAgeValidator()];

Result<Customer, ValidationErrors> sync = new Customer { Name = "Ada", Age = 36 }.ValidateAll(validators);
Result<Customer, ValidationErrors> task = await new Customer { Name = "Ada", Age = 36 }.ValidateAllAsync(validators);
Result<Customer, ValidationErrors> valueTask =
    await new Customer { Name = "Ada", Age = 36 }.ValidateAllValueTaskAsync(validators);
```

The asynchronous overloads forward the `CancellationToken` to every validator and surface
cancellation as `OperationCanceledException` instead of a validation failure. A `null` instance
or validator sequence throws `ArgumentNullException`; a `null` entry inside the sequence throws
`ArgumentException` naming `validators`.

## Native selection and per-call context data

Use `ValidateWithOptions` or `ValidateWithOptionsAsync` when you need native FluentValidation
12.2.0 selection. The `ValidationStrategy<T>` callback supports `IncludeRuleSets`,
`IncludeRulesNotInRuleSet`, `IncludeAllRuleSets` and `IncludeProperties` using FluentValidation's
own selection semantics. The original methods still call the original instance-based overloads.

```csharp
using System.Collections.Generic;
using FluentValidation;
using ResulTus.Validation.FluentValidation;

var selected = new Customer { Name = "Ada", Age = 17 }.ValidateWithOptions(
    new CustomerValidator(),
    options => options.IncludeProperties(customer => customer.Name),
    new Dictionary<string, object> { ["operation"] = "create" });
```

All opt-in methods create a new `ValidationContext<T>` with a shallow snapshot of the optional
root data dictionary; validator writes to its `RootContextData` remain local. Data values are
not deep-cloned, so callers should use immutable values or own their synchronization.
`ValidateAllWithOptions`, `ValidateAllWithOptionsAsync` and
`ValidateAllWithOptionsValueTaskAsync` apply the selection callback to a fresh context for each
validator, preserving order, duplicate errors and cancellation. A no-op callback selects native
default rules. For root data alone, use `_ => { }`. By default, validation failures remain
`Result.Failure` values. If a caller deliberately invokes FluentValidation's native
`ThrowOnFailures()` in the strategy callback, the native `ValidationException` propagates instead;
aggregation also stops on that exception. Do not opt into native throwing when a result-based
validation outcome is required. Selection is not a custom rules engine, and custom state and
severity are not projected into errors. No additional trimming or Native AOT
compatibility is implied by these overloads.

## Opt-in severity reports

Use `instance.ValidateReport(validator)` or `ValidateReportAsync` when native FluentValidation
severity matters. `ValidateAllReport` / `ValidateAllReportAsync` aggregate validators in
their original order, including duplicate incidents. Optional native selection and root
context data use a fresh context per validator, as in the existing opt-in options methods.
Native Warning and Info map to ValidationSeverity.Warning and Information; Error and unknown
native severities are blocking. Check `report.HasErrors` and retain the report for advisory
incidents. CustomState is not copied. The existing Validate/ValidateAll APIs continue to return
a typed failure for every native failure, regardless of severity. The report does not alter
FluentValidation rule selection or cascade, and asynchronous cancellation propagates.

The report adapter requires a Validation package containing `ValidationSeverity.Information`.
The existing public Validation 1.9.0 does not support this additive severity; the report adapter is
not compatible with that minimum.

## Related packages

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — required
  dependency: the result types and `Error`.
- [`ResulTus.Validation`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Validation/README.md)
  — required dependency: the failure types this package fills.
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
