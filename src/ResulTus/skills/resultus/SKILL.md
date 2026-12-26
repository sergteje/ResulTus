---
name: resultus
description: "Trigger: ResulTus, Result, Error, ErrorType, result pattern. Use core result types safely with zero-allocation success and failure paths."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when code uses `ResulTus` core types (`Result`, `Result<T>`, `Result<TSuccess, TError>`, `Error`, `ErrorType`), chooses between result tiers, or accesses an outcome.

## Hard Rules

- When an asynchronous operation already returns a unit or single-error value result, use `Result.TryResultAsync` (Task) or `Result.TryResultValueTaskAsync` (ValueTask) with an explicit non-cancellation exception classifier. The returned result is unchanged; cancellation propagates. Do not wrap it with ordinary `TryAsync` and accidentally create nested results.

- Never expose or read a naked `Value` property. Use `Match`, `TryGetValue`, `GetValueOrDefault`, `GetValueOr` or `Deconstruct`.
- Expected failures are values, not exceptions. Do not throw for expected outcomes; reserve exceptions for invalid arguments, cancellation and truly unexpected failures captured with `Error.FromException`.
- `Error` keeps no untyped payload. Put structured failure detail in the typed tier `Result<TSuccess, TError>`.
- Core settlement operations must keep 0 B heap allocation on success and failure. Avoid LINQ, boxing and allocating wrappers on hot paths.
- Treat `Result<T>` (32 B) and the generic tier's 13 B layout as intentional; do not propose changing them.
- `OperationCanceledException` is control flow and must propagate, never become a `Result` failure.

## Decision Gates

| Need | Choose |
| --- | --- |
| Unit success/failure with shared `Error` | `Result` |
| Value success with shared `Error` | `Result<T>` |
| Application-owned error type or structured payload | `Result<TSuccess, TError>` |
| Compile-time-unknown success type in infrastructure | `IResultOutcome` |
| Read the outcome | `Match` or `TryGetValue`; use safe accessors only when a default is explicit |

## Execution Steps

1. Pick the tier from the decision table.
2. Construct with `Result.Success()`, `Result<T>.Success(value)`, `Result<T>.Failure(error)` or the typed tier's `Failure(error)`.
3. Build shared errors with `Error.Validation`, `NotFound`, `Conflict`, `Unauthorized`, `Forbidden`, `Timeout`, `Cancelled`, `Unexpected` or `Error.Failure`, providing a stable code and optional message.
4. Consume with `Match` or `TryGetValue`; handle both paths explicitly.
5. Keep fluent chaining in `ResulTus.Extensions`, not in core types.

## Output Contract

Return code that names the chosen tier, preserves the explicit failure path, avoids naked `Value` access and keeps the zero-allocation contract. Explain any typed-error design briefly.

## References

No additional local files; this skill is self-contained.
