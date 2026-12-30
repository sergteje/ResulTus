# Collections

`ResulTus.Collections` lifts the result operators from a single value to sequences, arrays and read-only lists of
results. Every method lives in the `ResulTus.Collections` namespace. Fail-fast operations stop on the
first failure; explicit collecting operations such as `TraverseAll` preserve every outcome. The materializing
operations (`Sequence`, `Traverse`, `Partition`) return an exactly sized array, and the internal buffering used to
build it is a rented `ArrayPool<T>` buffer that is always returned.

There is one naming collision worth knowing up front: **`Combine` appears twice, in two packages, with different
meanings.** The binary value combiner `ResultExtensions.Combine` (in `ResulTus.Extensions`, documented in
[Functional operations](functional-operations.md)) combines two `Result<T>` into a tuple. The collection `Combine`
here reduces a whole sequence of unit `Result` into a single unit `Result`. They do not overlap: one takes two
value results, the other takes a sequence of unit results.

The examples share one setup:

```csharp
using ResulTus;
using ResulTus.Collections;

static Result<int> FetchRow(int id) =>
    id > 0 ? Result<int>.Success(id * 10) : Result<int>.Failure(Error.Validation("BAD_ROW"));

static Result SaveRecord(int id) =>
    id <= 0 ? Result.Failure(Error.Validation("BAD_ID")) : Result.Success();

public enum DomainError { NotFound, Invalid }
```

## The value tier — `Result<T>`

`ResultCollectionExtensions` provides the full set. Every operation that has an `IEnumerable<T>` overload also has
`T[]` and `IReadOnlyList<T>` overloads that read the count up front and index directly:

| Operation | Signature | Returns |
| --- | --- | --- |
| `Sequence` | `Sequence<T>(this IEnumerable<Result<T>>)` | `Result<IReadOnlyList<T>>` |
| `Traverse` | `Traverse<TSource, TOut>(this IEnumerable<TSource>, Func<TSource, Result<TOut>>)` | `Result<IReadOnlyList<TOut>>` |
| `Fold` | `Fold<T, TAcc>(this IEnumerable<Result<T>>, TAcc, Func<TAcc, T, TAcc>)` | `Result<TAcc>` |
| `FirstFailure` | `FirstFailure<T>(this IEnumerable<Result<T>>)` | `Error?` |
| `FirstSuccess` | `FirstSuccess<T>(this IEnumerable<Result<T>>)` | `Result<T>` |
| `Partition` | `Partition<T>(this IEnumerable<Result<T>>)` | `(T[] Successes, Error[] Failures)` |
| `Flatten` | `Flatten<T>(this IEnumerable<Result<T>>)` | `IEnumerable<T>` (lazy) |
| `ForEach` | `ForEach<T>(this IEnumerable<Result<T>>, Action<T>)` | `Result` |
| `AllSucceeded` | `AllSucceeded<T>(this IEnumerable<Result<T>>)` | `bool` |
| `AnySucceeded` | `AnySucceeded<T>(this IEnumerable<Result<T>>)` | `bool` |
| `NoneSucceeded` | `NoneSucceeded<T>(this IEnumerable<Result<T>>)` | `bool` |

`Sequence` collects the success values of an already-built sequence of results; `Traverse` maps each source
element through a fallible selector and collects the successes. Both fail with the first error. `Fold` reduces the
success values into one accumulator. `FirstFailure` returns the first error or `null`; `FirstSuccess` returns the
first success, else the first failure, else `Error.Unexpected("empty", "The sequence contains no results.")` for
an empty sequence. `Partition` splits a mixed batch so neither side is lost. `Flatten` lazily yields the success
values and skips failures. `ForEach` runs a side effect per success and reduces to a single `Result`.

```csharp
Result<IReadOnlyList<int>> rows = new[] { 1, 2, 3 }.Traverse(FetchRow);
// success: [10, 20, 30]

Result<IReadOnlyList<int>> all = new[] { FetchRow(1), FetchRow(2), FetchRow(3) }.Sequence();
// success: [10, 20, 30]

Result<int> total = new[] { FetchRow(1), FetchRow(2), FetchRow(3) }
    .Fold(0, static (sum, v) => sum + v);
// success: 60

(int[] succeeded, Error[] failed) = new[] { FetchRow(1), FetchRow(0), FetchRow(2) }.Partition();
// succeeded: [10, 20], failed: [BAD_ROW]

Error? firstFailure = new[] { FetchRow(0), FetchRow(2) }.FirstFailure();   // "BAD_ROW"
Result<int> firstSuccess = new[] { FetchRow(0), FetchRow(2) }.FirstSuccess();  // success: 20

Result visited = new[] { FetchRow(1), FetchRow(2) }.ForEach(v => Console.WriteLine(v));
// prints 10, then 20; returns success

IEnumerable<int> flattened = new[] { FetchRow(1), FetchRow(0), FetchRow(2) }.Flatten();
// lazily yields [10, 20]; the failure is skipped
```

The three aggregate predicates answer three questions about a batch, with defined empty-sequence behavior:

```csharp
bool allSucceeded = new[] { FetchRow(1), FetchRow(2) }.AllSucceeded();   // true (empty -> true)
bool anySucceeded = new[] { FetchRow(0), FetchRow(2) }.AnySucceeded();   // true (empty -> false)
bool noneSucceeded = new[] { FetchRow(0) }.NoneSucceeded();              // true (empty -> true)
```

## The unit tier — `Result`

`UnitResultCollectionExtensions` deliberately does **not** repeat `Sequence`: a unit result carries no value to
collect, so `Combine` is the whole operation. The tier offers `Combine`, `Fold`, `FirstFailure`, `ForEach` and the
three predicates.

```csharp
Result combined = new[] { SaveRecord(1), SaveRecord(2) }.Combine();
// success when every element succeeded, else the first failure

Result<int> count = new[] { SaveRecord(1), SaveRecord(2) }
    .Fold(0, static (acc) => acc + 1);   // success: 2
```

The unit `Fold` takes `Func<TAcc, TAcc>` — it has no per-element value, so the accumulator is stepped once per
successful element.

## The typed tier — `Result<TSuccess, TError>`

`TypedResultCollectionExtensions` mirrors the value tier without dropping the typed error. The failure it returns
is the **exact `TError` of the first failed element in source order** — never an aggregate of several errors. It
provides fail-fast `Sequence`, `Traverse` and `Fold`, plus `Partition`, `TryFirstFailure` and `AllSucceeded`.

```csharp
Result<IReadOnlyList<int>, DomainError> typedRows = new[] { 1, 2, 3 }.Traverse(id => id > 0
    ? Result<int, DomainError>.Success(id * 10)
    : Result<int, DomainError>.Failure(DomainError.Invalid));
// success: [10, 20, 30]
```

The typed inspection and partition operations support enumerable, array and read-only list inputs:

```csharp
var results = new[]
{
    Result<int, string?>.Success(42),
    Result<int, string?>.Failure(null),
    Result<int, string?>.Failure("invalid"),
};

var (successes, failures) = results.Partition(); // [42], [null, "invalid"]
bool failed = results.TryFirstFailure(out var firstError); // true, firstError is null
bool allSucceeded = results.AllSucceeded(); // false
```

`Partition` visits every element exactly once, returning exactly sized arrays with source order and duplicates
preserved independently in each. `TryFirstFailure` and `AllSucceeded` stop at the first failure.
For an empty source or an all-success source, `TryFirstFailure` returns false and sets the output to the
default value of the error type. A null error is not an absent failure: trust the returned boolean.
An empty source returns two empty arrays from `Partition` and true from `AllSucceeded`.
The typed tier does not offer `FirstSuccess`, `FirstFailure`, `Flatten`, `ForEach`, `AnySucceeded`
or `NoneSucceeded`.

## Collecting traversal

`TraverseAll` and `TraverseAllAsync` intentionally process all rows, even after functional failures.
The `TraversalReport<TSuccess, TError>` holds a read-only list of results in source order: its
zero-based list index is the input row index, and its success/failure counts add up to the total.
Value-tier selectors produce a report with `Error`; typed selectors preserve the exact typed error,
including null. The async operation is sequential and materializes the entire stream; cancellation
and exceptions propagate and no partial report is returned.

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

## Async collections

`ResultCollectionAsyncExtensions` covers sequences of result-producing tasks. `WhenAllAsync` awaits every task and
reports the first failure in enumeration order; `WhenAnyAsync` returns the first task to complete, whatever its
outcome. Both surface cancellation as `OperationCanceledException`.

```csharp
Result<IReadOnlyList<int>> awaited = await new[]
{
    Task.FromResult(FetchRow(1)),
    Task.FromResult(FetchRow(2)),
}.WhenAllAsync();
// success: [10, 20]

Result<int> raced = await new[]
{
    Task.FromResult(FetchRow(1)),
    Task.FromResult(FetchRow(2)),
}.WhenAnyAsync();
// the first task to complete, its outcome preserved (here: success 10)
```

`WhenAnyAsync` throws `ArgumentException` on an empty sequence.

### The streaming half — `IAsyncEnumerable<T>`

`SequenceAsync`, `TraverseAsync` and `PartitionAsync` mirror the three materializing value-tier operations over an
async stream: same names plus the suffix, same short-circuit on the first failure, same exactly sized result. Each
returns a `Task` of whatever the synchronous overload returns directly:

| Operation | Signature | Returns |
| --- | --- | --- |
| `SequenceAsync` | `SequenceAsync<T>(this IAsyncEnumerable<Result<T>>, CancellationToken = default)` | `Task<Result<IReadOnlyList<T>>>` |
| `TraverseAsync` | `TraverseAsync<TSource, TOut>(this IAsyncEnumerable<TSource>, Func<TSource, CancellationToken, Task<Result<TOut>>>, CancellationToken = default)` | `Task<Result<IReadOnlyList<TOut>>>` |
| `PartitionAsync` | `PartitionAsync<T>(this IAsyncEnumerable<Result<T>>, CancellationToken = default)` | `Task<(T[] Successes, Error[] Failures)>` |

```csharp
static async IAsyncEnumerable<Result<int>> StreamRows()
{
    await Task.CompletedTask;
    yield return FetchRow(1);
    yield return FetchRow(2);
}

Result<IReadOnlyList<int>> streamed = await StreamRows().SequenceAsync();
// success: [10, 20]

(int[] streamedSucceeded, Error[] streamedFailed) = await StreamRows().PartitionAsync();
// streamedSucceeded: [10, 20], streamedFailed: []
```

`SequenceAsync` stops at the first failure, exactly as `Sequence` does. `TraverseAsync` maps one element at a time,
in stream order and never in parallel, and stops invoking the mapper after the first failure, exactly as `Traverse`
does. `PartitionAsync` consumes the whole stream because neither side may be lost, and the two arrays it returns are
copies, never the rented pool buffer.

Cancellation is control flow. The token is checked before enumeration starts, passed to the source through
`WithCancellation` and to the `TraverseAsync` mapper, and checked again on every element, after the
mapper, and after the final move and disposal, so a cancelled token
rethrows `OperationCanceledException`. It never becomes a failed `Result`, not even when the source itself ignores
the token.

## Allocation

`Fold`, `FirstFailure` and the unit `Combine` allocate nothing for either source. `Sequence` and `Traverse`
allocate their output array; `Partition` allocates its two exactly sized output arrays (measured 4,048 B after the
pooled-buffer change). `docs/performance.md` is the authority for every number, and it records one accepted
structural difference: the indexed `Sequence`/`Traverse` overloads allocate their output array before the first
failure is known, so an early-failing large source costs the output array where the `IEnumerable<T>` path would
stop cheaply — accepted because a materializer cannot return its result without allocating it.
