---
name: resultus-collections
description: "Trigger: ResulTus.Collections, Sequence, Traverse, Fold, Partition, Flatten, WhenAllAsync, WhenAnyAsync, async streams. Combine collections of results."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when working with a sequence, array or read-only list of `Result` values, collecting successes and failures, or running async result collections and streams.

## Hard Rules

- Short-circuit on the first failure: enumeration stops and projections/actions after the failure never execute.
- Value tier uses `Sequence`, `Traverse`, `Fold`, `FirstFailure`, `FirstSuccess`, `Partition`, `Flatten`, `ForEach`, `AllSucceeded`, `AnySucceeded`, `NoneSucceeded`.
- Unit tier has `Combine` and `Fold` (no `Sequence`); the typed tier has only `Sequence`, `Traverse` and `Fold` and returns the exact first `TError`.
- Typed failures are never aggregated; select the first failure in source order. Use `Partition` only on the shared-error tiers.
- `WhenAllAsync` reports the first failure in enumeration order; `WhenAnyAsync` returns the first completed task and throws `ArgumentException` for an empty sequence.
- Cancellation is control flow: async streams check the token, pass it via `WithCancellation` and rethrow `OperationCanceledException`.
- Prefer the `T[]`/`IReadOnlyList<T>` overloads when the source already exposes a count; they avoid extra enumeration and can allocate exactly sized results.
- `Flatten` is lazy and skips failures; it is the only operation without array/list overloads.

## Decision Gates

| Goal | Operation |
| --- | --- |
| Collect existing results into one success list or first error | `Sequence` / `SequenceAsync` |
| Map each element through a fallible selector | `Traverse` / `TraverseAsync` |
| Reduce successful values | `Fold` |
| Split successes and errors | `Partition` / `PartitionAsync` |
| Inspect emptiness/outcomes without materializing | `AllSucceeded`, `AnySucceeded`, `NoneSucceeded`, `FirstFailure`, `FirstSuccess` |
| Run side effects for successes | `ForEach` |
| Await a task sequence | `WhenAllAsync`, `WhenAnyAsync` |

## Execution Steps

1. Confirm the element tier and whether the caller needs a materialized list or a scalar.
2. Pick the matching operation from the table; use `Traverse` instead of mapping then `Sequence`.
3. Keep short-circuit order: earlier failures win.
4. For async work pass `CancellationToken` and use `IAsyncEnumerable` overloads with cancellation.
5. Do not mix collection `Combine` (sequence of unit results) with the binary `ResultExtensions.Combine` in `ResulTus.Extensions`.

## Output Contract

Return code that uses the right tier operation, preserves first-failure semantics and cancellation, and names the materializing operation only when a collection is actually needed.

## References

No additional local files; this skill is self-contained.
