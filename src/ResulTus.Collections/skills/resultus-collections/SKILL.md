---
name: resultus-collections
description: "Trigger: ResulTus.Collections, Sequence, Traverse, Fold, Partition, TraverseAll, TraverseAllAsync, TraverseParallelAsync, TraverseParallelFailFastAsync, BatchAsync, TraverseBatchesAsync, Flatten, WhenAllAsync, WhenAnyAsync, async streams. Combine collections of results."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when working with a sequence, array or read-only list of `Result` values, collecting successes and failures, or running async result collections and streams.

## Hard Rules

- For sequential fail-fast operations, short-circuit on the first failure: enumeration stops and projections/actions after the failure never execute.
- Value tier uses `Sequence`, `Traverse`, `Fold`, `FirstFailure`, `FirstSuccess`, `Partition`, `Flatten`, `ForEach`, `AllSucceeded`, `AnySucceeded`, `NoneSucceeded`.
- Unit tier has `Combine` and `Fold` (no `Sequence`); the typed fail-fast tier has `Sequence`, `Traverse` and `Fold` and returns the exact first `TError`. The typed tier also offers `Partition`, `TryFirstFailure` and `AllSucceeded`.
- Typed `Partition` consumes all elements once, preserving order, duplicates and null errors. `TryFirstFailure` and `AllSucceeded` stop at the first failed result; the former returns true even for a null error. On empty input, partition arrays are empty, `TryFirstFailure` is false and `AllSucceeded` is true.
- Fail-fast typed operations select the first error. Use `TraverseAll` or `TraverseAllAsync` to collect every typed or value-tier result in a materialized read-only report, with the original zero-based index and outcome counts. These methods propagate exceptions and cancellation.
- Use `TraverseParallelAsync(selector, maxDegreeOfParallelism, ct)` only for independent async work. Its positive degree bounds in-flight operations and read-ahead, and the collected report retains source order. Functional failures are collected; exceptions or caller cancellation stop admission, signal and drain started work, then propagate. Do not promise rollback or immediate cancellation of non-cooperative work.
- Use `TraverseParallelFailFastAsync` when a functional failure should stop parallel admission, drain started work and select the lowest original index among actual failures. Caller cancellation and genuine faults propagate; only cooperative linked-token stop is internal. It returns an ordered read-only success list or one exact error, not partial outcomes or rollback.
- For large imports, use `BatchAsync` or `TraverseBatchesAsync` with a positive batch size and positive optional degree. Process each read-only report before requesting the next; global row index is Offset plus the report index. Cancellation/disposal propagate; previously yielded results and side effects are not rolled back.
- `WhenAllAsync` reports the first failure in enumeration order; `WhenAnyAsync` returns the first completed task and throws `ArgumentException` for an empty sequence.
- Cancellation is control flow: async streams check the token, pass it via `WithCancellation` and rethrow `OperationCanceledException`.
- Prefer the `T[]`/`IReadOnlyList<T>` overloads when the source already exposes a count; they avoid extra enumeration and can allocate exactly sized results.
- `Flatten` is lazy and skips failures; existing indexed overloads do not apply to collecting traversal.

## Decision Gates

| Goal | Operation |
| --- | --- |
| Collect existing results into one success list or first error | `Sequence` / `SequenceAsync` |
| Map each element through a fallible selector | `Traverse` / `TraverseAsync` |
| Collect every indexed outcome (including failures) | `TraverseAll` / `TraverseAllAsync` |
| Collect independent async work with bounded parallelism | `TraverseParallelAsync` |
| Stop parallel admission on functional failure | `TraverseParallelFailFastAsync` |
| Reduce successful values | `Fold` |
| Split successes and errors | `Partition` / `PartitionAsync` |
| Inspect emptiness/outcomes without materializing | `AllSucceeded`; typed `TryFirstFailure`; value/unit tier predicates as available |
| Run side effects for successes | `ForEach` |
| Await a task sequence | `WhenAllAsync`, `WhenAnyAsync` |

## Execution Steps

1. Confirm the element tier and whether the caller needs a materialized list or a scalar.
2. Pick the matching operation from the table; use `Traverse` instead of mapping then `Sequence`.
3. Keep the chosen semantics: earlier failures win in fail-fast traversal; collecting traversal preserves all outcomes.
4. For async work pass `CancellationToken` and use `IAsyncEnumerable` overloads with cancellation.
5. Do not mix collection `Combine` (sequence of unit results) with the binary `ResultExtensions.Combine` in `ResulTus.Extensions`.

## Output Contract

Return code that uses the right tier operation, preserves the selected fail-fast or collecting semantics and cancellation, and names the materializing operation only when a collection is actually needed.

## References

No additional local files; this skill is self-contained.
