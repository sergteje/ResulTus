---
name: resultus-validation
description: "Trigger: ResulTus.Validation, ValidationErrors, ValidationIssue, ValidationReport, ValidateAnnotations, ValidateAnnotationProperties. Return structured validation failures from ResulTus results."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when producing or consuming `ValidationErrors`/`ValidationIssue`, validating DataAnnotations, or mapping validation failures into `Result<TSuccess, ValidationErrors>`.

## Hard Rules

- `ValidationIssue` is a `readonly record struct` of `Field`, `Message` and optional `Code`; preserve field, message and code instead of collapsing failures to one string.
- `ValidationErrors` owns an ordered issue list; `ToDictionary()` groups messages by field preserving field and message order. An empty field name represents an object-level failure.
- Build an opt-in `ValidationReport` from `ValidationIncident(issue, severity)` values when warnings need to survive successful validation. A warning-only report is not a failure; retain the report. Project via `ToValidationErrors()` only when `HasErrors` is true; this projection explicitly excludes warnings.
- `ToError(code)` is deliberately lossy: use it only for paths that cannot carry structured detail; prefer the typed `Result<TSuccess, ValidationErrors>` tier for validation.
- `ValidateAnnotations<T>()` uses reflection and is annotated `[RequiresUnreferencedCode]`; do not call it from trimmed/AOT code without preserving metadata or using another validator.
- Use `instance.ValidateAnnotationProperties(nameof(Model.Property), ...)` only for selected top-level property attributes; selection is case-sensitive, non-empty and duplicate-free, and invalid names throw before property evaluation. It does not evaluate type-level attributes or `IValidatableObject.Validate`; selected property attributes can still read the entire object. A successful selection is not full-object validation, and this API also requires runtime metadata.
- Do not throw validation exceptions for invalid domain values; return a failure carrying every issue.

## Decision Gates

| Need | Use |
| --- | --- |
| Typed validation failure | `Result<T, ValidationErrors>` |
| Retain advisory warnings on success | `ValidationReport` with `ValidationSeverity.Warning` incidents |
| Query exact or nested field paths | `report.ForField(path, includeDescendants: true)` (ordinal; dot or opening bracket boundary) |
| Collapse to shared `Error` | `errors.ToError("VALIDATION_FAILED")` only when detail is not needed |
| Group by field for model-state style maps | `errors.ToDictionary()` |
| Validate DataAnnotations at runtime | `instance.ValidateAnnotations()` with trimming awareness |
| Validate explicitly selected property attributes | `instance.ValidateAnnotationProperties(nameof(Model.Property))` with the same trimming awareness and partial-success semantics |
| Fluent or compile-time validation | Use the Contracts or FluentValidation adapter packages instead |

## Execution Steps

1. Create `ValidationIssue(field, message, code)` values in deterministic order.
2. Build `new ValidationErrors(issues)`; the sequence is copied.
3. Return `Result<T, ValidationErrors>.Failure(errors)` on failure and `Success(instance)` on success.
4. For annotation-based validation call `ValidateAnnotations()` and inspect the returned error.
5. Check `HasErrors`, enumerate `Issues` or call `ToDictionary()`; avoid `ToError()` when consumers need fields.

## Output Contract

Return code that preserves structured issues, uses the typed validation result where detail matters, and flags the trimming limitation whenever DataAnnotations validation is suggested.

## References

No additional local files; this skill is self-contained.

Use `ValidationReport.FromResult` for explicitly classified evaluated issues. `Information` and `Warning` remain advisory; only errors block the report. The ordinary Result is unchanged.
