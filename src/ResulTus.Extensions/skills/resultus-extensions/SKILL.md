---
name: resultus-extensions
description: "Trigger: ResulTus.Extensions, Map, Bind, Ensure, Recover, MapError, Tap, Switch, Finally, Combine, Select, SelectMany, query syntax, async result operators. Build fluent result pipelines."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when composing `Result`, `Result<T>` or `Result<TSuccess, TError>` with fluent operators, async twins, conversions or error transformation.

## Hard Rules

- A failure short-circuits the pipeline untouched; never invoke a success delegate on a failure and never catch an expected failure to branch.
- Use `Map` for pure projection, `Bind` for another result-producing step and `Ensure` for a guard; do not use `Bind` just to wrap `Success` (analyzer `RESULT004`).
- `Ensure` predicates must depend on the guarded value; constant predicates are `RESULT006`.
- Async operators accept `Task<...>` or `ValueTask<...>` sources and forward `CancellationToken`; cancellation propagates as `OperationCanceledException`, never as a failure.
- Typed tier keeps its `TError`; `MapError` is the one operator that changes the error type. Do not convert typed errors to `Error` unless the consumer requires it.
- `Combine` receives already evaluated results and keeps the first error in argument order. Use `Bind` or `SelectMany` for dependent work; subsequent callbacks only execute on success. Query syntax is not database querying and may allocate compiler-generated objects.
- Reuse core `Match` for folding; it is an instance method, not an extension.

- Direct `BindAsync` on a synchronous `Result` or `Result<T>` accepts an async binder returning a unit or value result; a pre-cancelled token wins, and failed input skips the binder.
- Use `RequireValue` on `Result<T?>` for reference types only when the caller must explicitly classify success(null) as a failure. The factory is lazy and prior failure is retained.

## Decision Gates

| Need | Operator |
| --- | --- |
| Transform success value | `Map` / `MapAsync` |
| Chain another fallible step | `Bind` / `BindAsync` |
| Reject success when predicate fails | `Ensure` with eager or factory `Error` |
| Replace failure with fallback value/result | `Recover` / `RecoverAsync`; for single-error async recovery returning a result, use `RecoverResultAsync` |
| Transform the error on failure | `MapError` / `MapErrorAsync` |
| Side effect without changing outcome | `Tap`/`OnSuccess`, `OnFailure`, `Finally` |
| Run a branch and ignore result | `Switch` |
| Merge two value successes | `Combine` (value and typed tiers; typed also accepts a selector) |
| Compose dependent results in C# query syntax | `Select` / `SelectMany` (synchronous value and typed tiers) |
| Convert to/from values, exceptions, tiers | `ResultConversions`: `ToResult`, `ToNullable`, `ToUnitResult`, `ToException`, `ToErrorResult`, `ToGenericResult` |

## Execution Steps

1. Start from the result already returned by the operation; do not wrap it again (`RESULT005`).
2. Chain `Map`/`Bind`/`Ensure` in outcome order.
3. Use `MapError` only when a new error type is required.
4. Use `Recover` for fallback instead of branching with `IsSuccess`. For `Result<T>` use `RecoverResultAsync` when an async alternate operation can fail; guard eligibility by error code and return the original failure when ineligible. Never silently swallow authorization/infrastructure failures.
5. For async pipelines use the `Async` twins and pass the caller's token through.
6. Keep side effects in `Tap`/`OnFailure`/`Finally`; return the receiver unchanged.

## Output Contract

Return a fluent pipeline or conversion that short-circuits failures, uses the correct operator for the tier and propagates cancellation. Include the failure-path behavior in one short note.

## References

No additional local files; this skill is self-contained.
