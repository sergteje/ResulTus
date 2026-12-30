---
name: resultus-validation-fluentvalidation
description: "Trigger: ResulTus.Validation.FluentValidation, FluentValidation adapter, Validate, ValidateAll, ValidateAsync. Run FluentValidation validators into ResulTus results."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when the project already uses FluentValidation `IValidator<T>` and needs `Result<T, ValidationErrors>` output, multiple-validator aggregation or async validation through the adapter.

## Hard Rules

- The adapter runs FluentValidation validators and maps every failure to `ValidationIssue(PropertyName, ErrorMessage, ErrorCode)` in validator order.
- `Validate` throws `AsyncValidatorInvokedSynchronouslyException` when the validator has async rules; use `ValidateAsync` for those.
- `ValidateAll` / `ValidateAllAsync` / `ValidateAllValueTaskAsync` run every validator even after a failure and concatenate issues in validator order; empty sequences succeed.
- Null instance or null validator throws `ArgumentNullException`; a null element in a validator sequence throws `ArgumentException` naming `validators`.
- Async overloads forward the caller's `CancellationToken`; cancellation surfaces as `OperationCanceledException`, never a validation failure.
- Opt in to native ruleset/property selection using `ValidateWithOptions` and `ValidateWithOptionsAsync`; the matching `ValidateAllWithOptions`, `ValidateAllWithOptionsAsync` and `ValidateAllWithOptionsValueTaskAsync` create fresh root contexts for each validator. Input data dictionaries are shallow-copied; use immutable values and do not project arbitrary custom state.
- Keep validation failures as results by default. Calling native `ThrowOnFailures()` in an opt-in strategy explicitly requests exception-based behavior instead: `ValidationException` propagates and aggregation stops. Do not request it for result-based validation.
- This package is the only adapter that references FluentValidation; keep it isolated to projects that still use FluentValidation.

## Decision Gates

| Need | Call |
| --- | --- |
| One sync validator | `instance.Validate(validator)` |
| One async validator | `await instance.ValidateAsync(validator, cancellationToken)` |
| Several validators, run all | `ValidateAll` / `ValidateAllAsync` / `ValidateAllValueTaskAsync` |
| New validation code without FluentValidation dependency | Prefer `ResulTus.Contracts` fluent or generated validators |
| Structured model-state mapping | Consume `ValidationErrors.Issues` or `ToDictionary()` |

## Execution Steps

1. Reference `ResulTus.Validation.FluentValidation` only in projects that declare FluentValidation validators.
2. Add `using ResulTus.Validation.FluentValidation;` and call the matching extension.
3. Use `ValidateAsync` or the async `ValidateAll` overload when any validator may contain `MustAsync`.
4. Inspect the success value or `ValidationErrors.Issues`; map fields/messages/codes without losing detail.
5. Consider migrating new validators to the fluent `ResulTus.Contracts` surface when removing FluentValidation is the goal.

## Output Contract

Return code that picks the sync or async extension correctly, preserves all issues and cancellation, and avoids treating validation failure as an exception.

## References

No additional local files; this skill is self-contained.

Use `ValidateReport` / `ValidateAllReport` and async forms for native advisory severity. Unknown native severity is blocking, CustomState is not copied, and ordinary validation results are unchanged.
