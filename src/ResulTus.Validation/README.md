# ResulTus.Validation — structured validation failures

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Validation?label=nuget)](https://www.nuget.org/packages/ResulTus.Validation)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Validation?label=downloads)](https://www.nuget.org/packages/ResulTus.Validation)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-dark.png">
  <img src="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-light.png" alt="ResulTus - Make every result count." width="420">
</picture>

This package carries validation detail as the typed error of a
[ResulTus](https://github.com/sergteje/ResulTus) result. `Error` deliberately keeps no untyped
payload, so structured detail belongs to a `TError` that owns its own data; `ValidationErrors` is
that type for validation, and `ValidateAnnotations<T>()` produces it from
`System.ComponentModel.DataAnnotations` attributes.

## Install

```bash
dotnet add package ResulTus.Validation
```

## Dependencies

[`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
types and `Error`. It adds no other package reference.

## What you get

| Type | Shape |
| --- | --- |
| `ValidationIssue` | A `readonly record struct` of `Field`, `Message` and an optional `Code`. |
| `ValidationErrors` | A sealed class that owns the ordered `Issues` list. |
| `ValidationIncident`, `ValidationSeverity` | Opt-in issue and error/warning severity. |
| `ValidationReport` | An ordered, read-only snapshot of errors and warnings, retaining advisory issues even on success. |
| `DataAnnotationsValidationExtensions` | Whole-object `ValidateAnnotations<T>()` and property-only `ValidateAnnotationProperties<T>()`, returning `Result<T, ValidationErrors>`. |

`ValidationErrors` exposes `Issues`, `HasErrors`, `ToDictionary()` and `ToError()`:

```csharp
using ResulTus;
using ResulTus.Validation;

ValidationErrors errors = new(new[]
{
    new ValidationIssue("Age", "Age must be 18 or older"),
    new ValidationIssue("Age", "Age must be under 120"),
});

bool hasErrors = errors.HasErrors;                            // true
string[] ageMessages = errors.ToDictionary()["Age"];          // both messages, in field order
Error collapsed = errors.ToError("VALIDATION_FAILED");        // one Error, lossy by design
```

`ToDictionary()` groups messages by field, preserving field order and per-field message order. An
object-level failure is kept under the empty field name, the convention ASP.NET Core's `ModelState`
uses. `ToError(code = "Validation.Failed")` collapses the issues into a single
`ErrorType.Validation` error whose message states the count — use it only for paths that cannot
carry structured detail.

## Opt-in validation reports

`ValidationReport.FromResult(result, severitySelector)` projects the issues of a completed typed
validation result without re-running rules. Issues default to `Error`. A caller may explicitly
classify known issues as `Warning` or `Information`; `HasInformation` reports informational incidents.
Only `HasErrors` determines whether a report blocks. Existing ordinary results and validation
failure payloads remain unchanged. The selector cannot restore skipped validations.

Use a `ValidationReport` when validation produces advisory warnings as well as errors. Existing
`ValidationIssue`, `ValidationErrors`, annotation validation and adapters retain their current
failure-only contracts. Build the report explicitly from validation incidents; the existing
validators do not emit warnings automatically.

```csharp
using ResulTus.Validation;

var report = new ValidationReport(new[]
{
    new ValidationIncident(new ValidationIssue("Lines[2].Quantity", "Quantity must be positive", "QUANTITY")),
    new ValidationIncident(new ValidationIssue("DeliveryDate", "Review delivery date", "DELIVERY"), ValidationSeverity.Warning),
});

bool failed = report.HasErrors;     // true
bool hasWarnings = report.HasWarnings; // true
var lineIncidents = report.ForField("Lines", includeDescendants: true);
var errors = report.ToValidationErrors(); // explicit error-only projection
```

A report with no error incidents has `HasErrors == false`, even when `HasWarnings` is true.
Keep the report to present its warnings to the caller. `ToValidationErrors()` excludes warnings
and throws if the report contains no errors, so a warning-only report cannot be accidentally
projected to a failure payload.

`ForField(path)` matches the exact path using case-sensitive ordinal comparison; setting
`includeDescendants: true` also matches paths with a dot or opening bracket boundary after the
specified path (for example `Lines[2].Quantity`, but not `LinesTotal`, for `Lines`). An empty path
always selects object-level incidents only. The report and query results retain original ordering
and duplicates; the input sequence is copied and the returned collections are read-only.
An empty string is allowed as a field; null fields/messages and undefined severities are rejected.

## DataAnnotations

`ValidateAnnotations<T>()` runs DataAnnotations over **every** property of the instance, not only
the properties carrying `[Required]`, and returns a failure with one issue per violated attribute:

```csharp
using System.ComponentModel.DataAnnotations;

public sealed class SignUpRequest
{
    [Required]
    public string? Email { get; set; }

    [Range(18, 120)]
    public int Age { get; set; }
}
```

```csharp
using System;
using ResulTus;
using ResulTus.Validation;

var (isSuccess, _, errors) = new SignUpRequest { Email = "", Age = 17 }.ValidateAnnotations();

if (!isSuccess)
{
    foreach (ValidationIssue issue in errors!.Issues)
    {
        Console.WriteLine($"{issue.Field}: {issue.Message}");
    }
}
```

The method reflects over the validated type's properties, so it carries
`[RequiresUnreferencedCode]` instead of silencing the trim analyzer. A caller that trims must keep
the validated type's members reachable, or call it from code that is not trimmed.

### Selective property validation

For forms or partial edits, call `ValidateAnnotationProperties` with the exact top-level property
names that should be evaluated. It returns the same typed result as `ValidateAnnotations`:

```csharp
using ResulTus.Validation;

var (selectedValid, _, selectedErrors) = new SignUpRequest { Email = "user@example.com", Age = 17 }
    .ValidateAnnotationProperties(nameof(SignUpRequest.Email));
```

Here the selected property passes even though the full object's age is invalid. Success means only
that the selected properties passed their property attributes, not that the whole instance is valid.
The names are case-sensitive and checked before any property is read. An empty selection or an
empty, unknown, duplicate, nested or indexed property name throws `ArgumentException`; null
arguments throw `ArgumentNullException`. Issues keep the caller's selection order and preserve
explicit member names reported by attributes, falling back to the selected property when no member
name is provided.

Type-level attributes and `IValidatableObject.Validate` do not run in this property-only mode.
A selected property attribute (for example `[Compare]`) retains the full object as its validation
context and may read other properties. Use `ValidateAnnotations()` when full-object and object-level
rules are needed. Both APIs require runtime metadata and carry `[RequiresUnreferencedCode]`.

## Related packages

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — required
  dependency: the result types and `Error`.
- [`ResulTus.Validation.FluentValidation`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Validation.FluentValidation/README.md)
  — the same `ValidationErrors`, produced from an `IValidator<T>`.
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
