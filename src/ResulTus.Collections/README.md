# ResulTus.Collections — result operations over sequences

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Collections?label=nuget)](https://www.nuget.org/packages/ResulTus.Collections)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Collections?label=downloads)](https://www.nuget.org/packages/ResulTus.Collections)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-dark.png">
  <img src="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-light.png" alt="ResulTus - Make every result count." width="420">
</picture>

This package lifts the [ResulTus](https://github.com/sergteje/ResulTus) operators from a single value
to sequences, arrays and read-only lists of results. Everything lives in the `ResulTus.Collections`
namespace. Fail-fast operations stop at the first failure; explicit collecting operations such as
TraverseAll preserve every outcome. The materializing Sequence, Traverse and Partition operations build exactly sized arrays.

## Install

```bash
dotnet add package ResulTus.Collections
```

## Dependencies

[`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
types and `Error` these operations consume and produce. It adds no other package reference.

## What you get

| Tier | Operations |
| --- | --- |
| Value `Result<T>` | `Sequence`, `Traverse`, `Fold`, `FirstFailure`, `FirstSuccess`, `Partition`, `Flatten`, `ForEach`, `AllSucceeded`, `AnySucceeded`, `NoneSucceeded` |
| Unit `Result` | `Combine`, `Fold`, `FirstFailure`, `ForEach`, `AllSucceeded`, `AnySucceeded`, `NoneSucceeded` |
| Typed `Result<TSuccess, TError>` | `Sequence`, `Traverse`, `Fold`, `Partition`, `TryFirstFailure`, `AllSucceeded` |
| Async tasks | `WhenAllAsync`, `WhenAnyAsync` |
| Async streams | `SequenceAsync`, `TraverseAsync`, `PartitionAsync` |
| Collecting traversal | `TraverseAll`, `TraverseAllAsync`, `TraverseParallelAsync`, `BatchAsync`, `TraverseBatchesAsync` (value and typed reports) |

Existing synchronous fail-fast and inspection operations except `Flatten` also have `T[]` and `IReadOnlyList<T>` overloads that read the count
up front and index directly.

The unit tier has no `Sequence`: a unit result carries no value to collect, so `Combine` is the whole
operation. The typed tier offers fail-fast `Sequence`, `Traverse` and `Fold`, plus `Partition`,
`TryFirstFailure` and `AllSucceeded`. The collecting traversal is available for both the value and typed tiers.

## Collecting traversal

`TraverseAll` and `TraverseAllAsync` intentionally process all rows, even after functional failures.
The `TraversalReport<TSuccess, TError>` holds a read-only list of results in source order: its
zero-based list index is the input row index, and its success/failure counts add up to the total.
Value-tier selectors produce a report with `Error`; typed selectors preserve the exact typed error,
including null. The async operation is sequential and materializes the entire stream; cancellation
and exceptions propagate and no partial report is returned.

```csharp
using ResulTus;
using ResulTus.Collections;

var report = new[] { 10, 0, 20 }.TraverseAll(static value => value == 0
    ? Result<int, string>.Failure("invalid")
    : Result<int, string>.Success(value));

int processed = report.ProcessedCount; // 3
int failed = report.FailureCount;      // 1
bool rowFailed = report.Results[1].IsFailure;
```

### Bounded parallel collecting traversal

`TraverseParallelAsync` is an explicit opt-in for independent asynchronous work. It accepts an
`IAsyncEnumerable<T>`, a cancellation-aware typed or value-tier selector, and a positive
`maxDegreeOfParallelism`. It returns the same read-only report as `TraverseAllAsync`.

```csharp
using System.Collections.Generic;
using System.Threading.Tasks;
using ResulTus;
using ResulTus.Collections;

static async IAsyncEnumerable<int> ImportRows()
{
    await Task.CompletedTask;
    yield return 10;
    yield return 0;
    yield return 20;
}

var parallelReport = await ImportRows().TraverseParallelAsync(
    static (row, _) => Task.FromResult(row == 0
        ? Result<int, string>.Failure("invalid row")
        : Result<int, string>.Success(row)),
    maxDegreeOfParallelism: 2);
```

- A sliding window admits at most the configured number of unharvested selector tasks, and it
  reads the next row only when a slot is available. It refills as tasks complete, even when the
  oldest input is still running. No `Task.Run` or unbounded producer queue is used.
- The report indexes are the original source positions, regardless of completion order. Functional
  failures, nullable errors and duplicates are collected rather than stopping admission. This is
  the collecting strategy; fail-fast parallel traversal is not part of this overload.
- Caller cancellation and exceptions stop admission and signal cooperation via a linked token.
  Every started task is awaited and its exception observed, and the async enumerator is disposed.
  The first observed operational exception is preserved over secondary internal cancellation;
  caller cancellation takes precedence. Exceptions and cancellation propagate, with no partial report.
- A selector or source that ignores cancellation can delay completion. Side effects already
  initiated are not rolled back; callers must make parallel operations safe for concurrent execution.
  Scheduler storage is bounded by the degree of parallelism, but the materialized report still
  occupies space proportional to the number of source rows.

### Bounded parallel fail-fast traversal

Choose `TraverseParallelFailFastAsync(selector, maxDegreeOfParallelism, cancellationToken)`
when any functional failure must stop admitting independent import rows. Typed and value-tier
overloads return a read-only success list in source order or a single failure. Unlike collecting
traversal, there is no partial success report. When several admitted selectors return functional
failures, the lowest original input index among those actual failures wins, including a null
typed error. A lower-index selector canceled cooperatively is not a failure.

A bounded sliding window, without a producer queue, reserves no more than the positive degree
of parallelism. An already outstanding source read may finish after stop but does not admit its
element. Admission is checked before invoking a selector; previously admitted work is drained
and the enumerator disposed. Both source and selectors receive a linked token. Caller
cancellation wins over a genuine exception and functional outcomes; genuine exceptions
(including unrelated cancellation and disposal faults) win over functional failures.
Only cancellation carrying the signaled linked token is internal stop.
Non-cooperative work can delay completion and initiated side effects are not rolled back.
Scheduler storage is bounded by the degree; successful results are materialized.

### Incremental bounded batches

Use `BatchAsync(batchSize, cancellationToken)` to read one nonempty, read-only snapshot at a
time, including the final incomplete batch. Use `TraverseBatchesAsync(selector, batchSize,
maxDegreeOfParallelism, cancellationToken)` to yield independent collecting reports for
value-tier or typed outcomes. Every returned tuple has an `Offset` (zero-based global row
index as a long) and a `Report`; add the report-local index to the offset to identify an
error or success globally. Degree defaults to one. Each batch is fully read before processing;
concurrency is bounded within that batch and outcomes remain in input order. No next batch
is read until the consumer advances. The consumer decides whether to retain previous reports.

Both sizes must be positive; arguments are validated on enumeration. Empty input yields
nothing. Cancellation (including the consumer enumeration token) and exceptions propagate,
dispose the source, and never yield an incomplete report. Already delivered reports or
completed side effects are not rolled back. Source storage, report storage and in-flight work
are bounded by batch size and degree, excluding caller-retained snapshots and payload-owned
memory. No whole-source materialization or retry is performed.

Parallel batch traversal remains collecting, including an entirely failed batch; duplicate source
rows and null typed errors keep their own positions. Reports already yielded are independent of
later batches. Normal end of input yields the final partial batch, but a source exception while
filling a later batch discards that buffered input without running its selectors. Offset addition is
checked; it does not silently wrap. Use the separate fail-fast traversal when one failed outcome
should stop admission; batch traversal does not implicitly opt into fail-fast behavior.

### Value tier — `Result<T>`

```csharp
using ResulTus;
using ResulTus.Collections;

Result<int>[] fetched = new[]
{
    Result<int>.Success(10),
    Result<int>.Success(20),
};

Result<IReadOnlyList<int>> sequenced = fetched.Sequence();                     // [10, 20]
Result<IReadOnlyList<int>> mapped = new[] { 1, 2, 3 }
    .Traverse(id => Result<int>.Success(id * 10));                             // [10, 20, 30]
Result<int> total = fetched.Fold(0, static (sum, value) => sum + value);       // success: 30
```

`Sequence` collects the success values of an already-built sequence; `Traverse` maps each source
element through a fallible selector and collects the successes. Both fail with the first error.
`Fold` reduces the success values into one accumulator.

```csharp
using ResulTus;
using ResulTus.Collections;

Result<int>[] batch = new[]
{
    Result<int>.Success(10),
    Result<int>.Failure(Error.Validation("BAD_ROW")),
};

(int[] successes, Error[] failures) = batch.Partition();   // [10] and [BAD_ROW]
bool allSucceeded = batch.AllSucceeded();                  // false
Error? firstFailure = batch.FirstFailure();                // "BAD_ROW"
IEnumerable<int> values = batch.Flatten();                 // lazily yields [10]
```

`FirstSuccess` returns the first success, else the first failure, else an
`Error.Unexpected("empty", ...)` for an empty sequence. `Flatten` is lazy and skips failures.
`ForEach` runs a side effect per success and reduces to a single `Result`. `AllSucceeded` is `true`
and `NoneSucceeded` is `true` for an empty sequence; `AnySucceeded` is `false`.

### Unit tier — `Result`

```csharp
using ResulTus;
using ResulTus.Collections;

Result[] saves = new[] { Result.Success(), Result.Success() };

Result combined = saves.Combine();                          // success
Result<int> steps = saves.Fold(0, static acc => acc + 1);   // success: 2
```

The unit `Fold` takes `Func<TAcc, TAcc>`: there is no per-element value, so the accumulator is
stepped once per successful element.

### Typed tier — `Result<TSuccess, TError>`

```csharp
using ResulTus;
using ResulTus.Collections;

Result<IReadOnlyList<int>, Error> rows = new[] { 1, 2, 3 }
    .Traverse(id => Result<int, Error>.Success(id * 10));   // [10, 20, 30]
```

Fail-fast operations return the exact `TError` of the first failed element in source order, never an
aggregate of several errors. For inspection, the boolean returned by `TryFirstFailure` tells you
whether a failure occurred, even if its error is null. It and `AllSucceeded` stop at the first failure.
`Partition` visits all elements once and preserves order, duplicates and null errors in exactly sized arrays.
Empty sources return an empty partition, no first failure and `true` from `AllSucceeded`.

### Async collections

`WhenAllAsync` awaits every task and reports the first failure in enumeration order;
`WhenAnyAsync` returns the first task to complete, whatever its outcome. Both surface cancellation
as `OperationCanceledException`, and `WhenAnyAsync` throws `ArgumentException` on an empty sequence.

```csharp
using System.Threading.Tasks;
using ResulTus;
using ResulTus.Collections;

Result<IReadOnlyList<int>> awaited = await new[]
{
    Task.FromResult(Result<int>.Success(10)),
    Task.FromResult(Result<int>.Success(20)),
}.WhenAllAsync();                                   // success: [10, 20]

Result<int> raced = await new[]
{
    Task.FromResult(Result<int>.Success(10)),
}.WhenAnyAsync();                                   // the first task to complete
```

`SequenceAsync`, `TraverseAsync` and `PartitionAsync` are the same three materializing operations over an
`IAsyncEnumerable<T>`. They produce the outcome the synchronous `Sequence`, `Traverse` and `Partition` produce for
the same sequence: the same order, the same first failure, and the same exactly sized result built from a rented
pool buffer that is returned on every exit path.

```csharp
using System.Threading.Tasks;
using ResulTus;
using ResulTus.Collections;

static async IAsyncEnumerable<Result<int>> StreamRows()
{
    await Task.CompletedTask;
    yield return Result<int>.Success(10);
    yield return Result<int>.Success(20);
}

Result<IReadOnlyList<int>> streamed = await StreamRows().SequenceAsync();   // success: [10, 20]

(int[] streamedValues, Error[] streamedErrors) = await StreamRows().PartitionAsync();
// [10, 20] and []
```

Cancellation is control flow. The token is checked before enumeration starts, passed to the source through
`WithCancellation` and to the `TraverseAsync` mapper, and checked again on every element, after the
mapper, and after the final move and disposal. A cancelled token rethrows
`OperationCanceledException`; it never becomes a failed `Result`, not even when the source ignores the token.

### `Combine` has two meanings

`Combine` exists in two packages. The collection `Combine` here reduces a whole sequence of unit
results into one unit `Result`. The binary combiner
[`ResultExtensions.Combine`](https://github.com/sergteje/ResulTus/blob/main/docs/functional-operations.md)
in `ResulTus.Extensions` merges two value results into a tuple. They do not overlap.

## Related packages

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — required
  dependency: the core result types.
- [`ResulTus.Extensions`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Extensions/README.md)
  — the per-value fluent operators these sequence operations mirror.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Full documentation on GitHub](https://github.com/sergteje/ResulTus#readme) — contract, guides,
  benchmarks.
- Guides: [collections](https://github.com/sergteje/ResulTus/blob/main/docs/collections.md),
  [functional operations](https://github.com/sergteje/ResulTus/blob/main/docs/functional-operations.md),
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
