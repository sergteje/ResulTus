// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Collections;

var batch = new[] { Result<int>.Success(21), Result<int>.Success(21) }.Sequence();
if (!batch.TryGetValue(out var values) || values is null || values.Sum() != 42)
    throw new InvalidOperationException("Sequence failed.");

var report = new[] { 21, 0, 21 }.TraverseAll(static value => value == 0
    ? Result<int, string>.Failure("invalid")
    : Result<int, string>.Success(value));
if (report.ProcessedCount != 3 || report.SuccessCount != 2 || report.FailureCount != 1
    || !report.Results[1].TryGetError(out var error) || error != "invalid")
    throw new InvalidOperationException("Collecting traversal failed.");

var streamed = await Rows().TraverseAllAsync(static (value, _) => Task.FromResult(
    value == 0 ? Result<int>.Failure(Error.Validation("BAD_ROW")) : Result<int>.Success(value)));
if (streamed.ProcessedCount != 3 || streamed.FailureCount != 1 || !streamed.Results[1].IsFailure)
    throw new InvalidOperationException("Async collecting traversal failed.");

var outcomes = new[]
{
    Result<int, string?>.Success(42),
    Result<int, string?>.Failure(null),
};
var partition = outcomes.Partition();
if (partition.Successes.Length != 1 || partition.Successes[0] != 42
    || partition.Failures.Length != 1 || partition.Failures[0] is not null
    || !outcomes.TryFirstFailure(out var firstFailure) || firstFailure is not null
    || outcomes.AllSucceeded())
    throw new InvalidOperationException("Typed collection inspection failed.");

var parallel = await Rows().TraverseParallelAsync(static (value, _) => Task.FromResult(
    value == 0 ? Result<int, string?>.Failure(null) : Result<int, string?>.Success(value)), 2);
if (parallel.ProcessedCount != 3 || parallel.SuccessCount != 2 || parallel.FailureCount != 1
    || !parallel.Results[1].TryGetError(out var parallelError) || parallelError is not null)
    throw new InvalidOperationException("Parallel collecting traversal failed.");

var stopped = await Rows().TraverseParallelFailFastAsync(static (value, _) => Task.FromResult(
    value == 0 ? Result<int, string?>.Failure(null) : Result<int, string?>.Success(value)), 2);
if (!stopped.TryGetError(out var stoppedError) || stoppedError is not null)
    throw new InvalidOperationException("Parallel fail-fast traversal failed.");

var completed = await Rows().TraverseParallelFailFastAsync(static (value, _) =>
    Task.FromResult(Result<int>.Success(value)), 2);
if (!completed.TryGetValue(out var completedValues) || completedValues is null
    || !completedValues.SequenceEqual(new[] { 21, 0, 21 }))
    throw new InvalidOperationException("Parallel fail-fast success ordering failed.");

var batches = new List<(long Offset, TraversalReport<int, Error> Report)>();
await foreach (var item in Rows().TraverseBatchesAsync(static (value, _) => Task.FromResult(
    value == 0 ? Result<int>.Failure(Error.Validation("BAD_ROW")) : Result<int>.Success(value)), 2, 2))
    batches.Add(item);
if (batches.Count != 2 || batches[0].Offset != 0 || batches[1].Offset != 2
    || batches[0].Report.FailureCount != 1 || batches[1].Report.SuccessCount != 1)
    throw new InvalidOperationException("Incremental batch traversal failed.");

static async IAsyncEnumerable<int> Rows()
{
    await Task.CompletedTask;
    yield return 21;
    yield return 0;
    yield return 21;
}
