---
name: resultus-testing
description: "Trigger: ResulTus.Testing, ShouldSucceed, ShouldFail, TestValidate, ShouldHaveValidationErrorFor. Assert ResulTus results and contract validation."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when writing tests for `Result`, `Result<T>`, `Result<TSuccess, TError>`, async result receivers or `ResulTus.Contracts` validators, for any test framework.

## Hard Rules

- The package references no test framework or assertion library; assertions throw `ResultAssertionException` or `ContractValidationAssertionException`, which every runner reports as a failure.
- `ShouldSucceed()` returns the payload (the unit result, `T` or `TSuccess`); `ShouldFail()` returns the error (`Error` or `TError`). Do not cast or inspect twice.
- Failed assertion messages never print success values; only errors and typed error descriptions appear.
- Async helpers (`ShouldSucceedAsync`/`ShouldFailAsync`) await a `Task` or `ValueTask` once and return the same payload; null `Task` throws `ArgumentNullException`, faulted/cancelled receivers propagate.
- Typed error describer overloads (`ShouldSucceed(result, describe)` and async twins) run only when a test fails, never on success.
- For contracts, call `validator.TestValidate(instance)` / `TestValidateAsync(instance, token)`; use `ShouldHaveValidationErrorFor(x => x.Property)` (or explicitly named path) and `WithMessage` / `WithErrorCode` for field assertions.
- `ShouldNotHaveValidationErrorFor`, `ShouldHaveAnyValidationError` and `ShouldNotHaveAnyValidationError` cover absence; do not assert by stringifying issues.

- For indexed typed-result lists use `ShouldFailAt(index)` or its task counterpart. For validation reports use `ShouldHaveIncident(field, code)`; both keep typed payloads, and report matches preserve duplicates and order.

## Decision Gates

| Subject | Helper |
| --- | --- |
| Unit `Result` | `ShouldSucceed()` returns result; `ShouldFail()` returns `Error` |
| `Result<T>` | `ShouldSucceed()` returns `T`; `ShouldFail()` returns `Error` |
| Typed result | `ShouldSucceed()` returns `TSuccess`; `ShouldFail()` returns `TError` |
| Async result | `ShouldSucceedAsync` / `ShouldFailAsync` |
| Custom typed error rendering | Pass `describe` to `ShouldSucceed` / async twin |
| Contract validation | `TestValidate` / `TestValidateAsync` then field assertions |

## Execution Steps

1. Add `using ResulTus.Testing;` in the test project.
2. Exercise the real public operation that returns a result.
3. Assert success payload or failure error with the matching helper.
4. For async handlers assert the awaited or `ValueTask` result directly with async helpers.
5. For contracts assert the expected field, message and code; include both failure and success cases.

## Output Contract

Return test code using framework-independent ResulTus assertions that checks the observable payload or validation issue without converting to exceptions manually.

## References

No additional local files; this skill is self-contained.
