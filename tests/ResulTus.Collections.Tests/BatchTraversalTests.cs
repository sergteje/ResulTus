// Copyright (c) ResulTus. All rights reserved.

using System.Runtime.CompilerServices;

namespace ResulTus.Collections.Tests;

/// <summary>Exercises bounded, incremental source and report batches.</summary>
public sealed class BatchTraversalTests
{
    /// <summary>Boundary sizes preserve order and the incomplete final batch.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    public async Task Batch_ShouldPreserveSnapshots(int count, int batchCount)
    {
        var token = TestContext.Current.CancellationToken;
        var batches = new List<IReadOnlyList<int>>();
        await foreach (var batch in Rows(count).BatchAsync(3, token))
            batches.Add(batch);

        Assert.Equal(batchCount, batches.Count);
        Assert.Equal(Enumerable.Range(0, count), batches.SelectMany(batch => batch));
        Assert.All(batches, batch => Assert.InRange(batch.Count, 1, 3));
        if (batches.Count > 1)
        {
            Assert.NotSame(batches[0], batches[1]);
            Assert.Throws<NotSupportedException>(() => ((IList<int>)batches[0])[0] = 100);
        }
    }

    /// <summary>Typed null errors and global offsets survive across independently consumed reports.</summary>
    [Fact]
    public async Task Reports_ShouldPreserveGlobalPositionsAndAvoidReadAhead()
    {
        var token = TestContext.Current.CancellationToken;
        int reads = 0, disposed = 0;
        var source = Rows(5, () => reads++, () => disposed++);
        await using var cursor = source.TraverseBatchesAsync(static (value, _) => Task.FromResult(
            value == 2 ? Result<int, string?>.Failure(null) : Result<int, string?>.Success(value)), 2, 2, token)
            .GetAsyncEnumerator(token);

        Assert.True(await cursor.MoveNextAsync());
        var first = cursor.Current;
        Assert.Equal(0L, first.Offset);
        Assert.Equal(2, reads);
        Assert.True(await cursor.MoveNextAsync());
        var second = cursor.Current;
        Assert.Equal(2L, second.Offset);
        Assert.Equal(4, reads);
        Assert.True(second.Report.Results[0].TryGetError(out var error));
        Assert.Null(error);
        Assert.Equal(1, second.Report.FailureCount);
        Assert.True(await cursor.MoveNextAsync());
        Assert.Equal(4L, cursor.Current.Offset);
        Assert.Single(cursor.Current.Report.Results);
        Assert.False(await cursor.MoveNextAsync());
        Assert.Equal(1, disposed);
        Assert.Equal(2, first.Report.ProcessedCount);
        Assert.True(first.Report.Results[0].TryGetValue(out var firstValue));
        Assert.Equal(0, firstValue);
    }

    /// <summary>Consuming one report from an unbounded async source releases it without prefetching.</summary>
    [Fact]
    public async Task Break_ShouldDisposeInfiniteSource()
    {
        var token = TestContext.Current.CancellationToken;
        int reads = 0, disposed = 0;
        await foreach (var (offset, report) in Rows(int.MaxValue, () => reads++, () => disposed++)
            .TraverseBatchesAsync(static (value, _) => Task.FromResult(Result<int>.Success(value)), 3, cancellationToken: token))
        {
            Assert.Equal(0L, offset);
            Assert.Equal(3, report.SuccessCount);
            break;
        }

        Assert.Equal(3, reads);
        Assert.Equal(1, disposed);
    }

    /// <summary>Reading and processing observe the enumerator token, even with an independent caller token.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancellation_ShouldStopAndDispose(bool duringRead)
    {
        var token = TestContext.Current.CancellationToken;
        using var stop = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposed = false;

        async IAsyncEnumerable<int> Input([EnumeratorCancellation] CancellationToken ct = default)
        {
            try
            {
                if (duringRead)
                {
                    entered.SetResult();
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                }
                yield return 1;
            }
            finally
            {
                disposed = true;
            }
        }

        async Task<Result<int>> Select(int value, CancellationToken ct)
        {
            entered.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return Result<int>.Success(value);
        }

        await using var cursor = Input().TraverseBatchesAsync(Select, 1, cancellationToken: token)
            .GetAsyncEnumerator(stop.Token);
        var pending = cursor.MoveNextAsync().AsTask();
        try
        {
            await entered.Task.WaitAsync(token);
            stop.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(token));
            Assert.True(disposed);
        }
        finally
        {
            stop.Cancel();
            try { await pending; }
            catch (OperationCanceledException) { }
        }
    }

    /// <summary>Parallel selectors finish out of order without prefetching a following batch.</summary>
    [Fact]
    public async Task Parallel_ShouldBoundWorkAndPreserveOrdering()
    {
        var token = TestContext.Current.CancellationToken;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var started = Enumerable.Range(0, 3).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        var gates = Enumerable.Range(0, 3).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        var reads = 0;
        var active = 0;
        var peak = 0;
        async Task<Result<int>> Select(int value, CancellationToken ct)
        {
            peak = Math.Max(peak, Interlocked.Increment(ref active));
            started[value].SetResult();
            try
            {
                await gates[value].Task.WaitAsync(ct);
                return Result<int>.Success(value);
            }
            finally
            {
                Interlocked.Decrement(ref active);
            }
        }

        await using var cursor = Rows(5, () => reads++).TraverseBatchesAsync(Select, 3, 2, stop.Token)
            .GetAsyncEnumerator(stop.Token);
        var pending = cursor.MoveNextAsync().AsTask();
        try
        {
            await started[1].Task.WaitAsync(token);
            Assert.Equal(3, reads);
            Assert.False(started[2].Task.IsCompleted);
            gates[1].SetResult();
            await started[2].Task.WaitAsync(token);
            gates[2].SetResult();
            gates[0].SetResult();
            Assert.True(await pending.WaitAsync(token));
            Assert.Equal(2, peak);
            Assert.Equal(0, active);
            Assert.Equal(3, reads);
            Assert.Equal(new[] { 0, 1, 2 }, cursor.Current.Report.Results.Select(result =>
                result.TryGetValue(out var value) ? value : -1));
        }
        finally
        {
            stop.Cancel();
            foreach (var gate in gates)
                gate.TrySetCanceled(stop.Token);
            try { await pending; }
            catch (OperationCanceledException) { }
        }
    }

    /// <summary>Parallel collecting reports retain all failed rows, nullable errors, duplicate successes and global offsets.</summary>
    [Fact]
    public async Task Parallel_ShouldPreserveAllFailedBatchAndDuplicateRowsAcrossOffsets()
    {
        var token = TestContext.Current.CancellationToken;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var started = Enumerable.Range(0, 5).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        var gates = Enumerable.Range(0, 5).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        var finished = Enumerable.Range(0, 5).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        int reads = 0, enumerations = 0, disposed = 0, active = 0, peak = 0;
        var rows = new[] { 7, 7, 9, 11, 11 };

        async IAsyncEnumerable<(int Ordinal, int Payload)> Input([EnumeratorCancellation] CancellationToken ct = default)
        {
            enumerations++;
            try
            {
                await Task.CompletedTask;
                for (var index = 0; index < rows.Length; index++)
                {
                    ct.ThrowIfCancellationRequested();
                    reads++;
                    yield return (index, rows[index]);
                }
            }
            finally
            {
                disposed++;
            }
        }

        async Task<Result<int, string?>> Select((int Ordinal, int Payload) row, CancellationToken ct)
        {
            peak = Math.Max(peak, Interlocked.Increment(ref active));
            started[row.Ordinal].SetResult();
            try
            {
                await gates[row.Ordinal].Task.WaitAsync(ct);
                return row.Ordinal < 3
                    ? Result<int, string?>.Failure(row.Payload == 7 ? null : "invalid")
                    : Result<int, string?>.Success(row.Payload);
            }
            finally
            {
                Interlocked.Decrement(ref active);
                finished[row.Ordinal].SetResult();
            }
        }

        await using var cursor = Input().TraverseBatchesAsync(Select, 3, 2, stop.Token)
            .GetAsyncEnumerator(stop.Token);
        var pending = cursor.MoveNextAsync().AsTask();
        try
        {
            await started[1].Task.WaitAsync(token);
            Assert.Equal(3, reads);
            Assert.Equal(1, enumerations);
            Assert.False(started[2].Task.IsCompleted);
            gates[1].SetResult();
            await started[2].Task.WaitAsync(token);
            gates[2].SetResult();
            await finished[2].Task.WaitAsync(token);
            gates[0].SetResult();
            Assert.True(await pending.WaitAsync(token));

            var first = cursor.Current;
            Assert.Equal(0L, first.Offset);
            Assert.Equal(3, first.Report.ProcessedCount);
            Assert.Equal(3, first.Report.FailureCount);
            Assert.Equal(0, first.Report.SuccessCount);
            Assert.Equal(new string?[] { null, null, "invalid" }, first.Report.Results.Select(row =>
                row.TryGetError(out var error) ? error : "unexpected success"));
            Assert.Equal(3, reads);
            Assert.Equal(0, active);
            Assert.False(started[3].Task.IsCompleted);

            pending = cursor.MoveNextAsync().AsTask();
            await started[4].Task.WaitAsync(token);
            Assert.Equal(5, reads);
            gates[4].SetResult();
            await finished[4].Task.WaitAsync(token);
            gates[3].SetResult();
            Assert.True(await pending.WaitAsync(token));

            var second = cursor.Current;
            Assert.Equal(3L, second.Offset);
            Assert.Equal(2, second.Report.ProcessedCount);
            Assert.Equal(2, second.Report.SuccessCount);
            Assert.Equal(new[] { 11, 11 }, second.Report.Results.Select(row =>
                row.TryGetValue(out var value) ? value : -1));
            Assert.NotSame(first.Report, second.Report);
            Assert.Equal(3, first.Report.FailureCount);
            Assert.Equal(new string?[] { null, null, "invalid" }, first.Report.Results.Select(row =>
                row.TryGetError(out var error) ? error : "unexpected success"));
            Assert.Equal(2, peak);
            Assert.Equal(0, active);
            Assert.False(await cursor.MoveNextAsync());
            Assert.Equal(1, enumerations);
            Assert.Equal(1, disposed);
        }
        finally
        {
            stop.Cancel();
            foreach (var gate in gates)
                gate.TrySetCanceled(stop.Token);
            try { await pending; }
            catch (OperationCanceledException) { }
        }
    }

    /// <summary>Source faults after one report discard a partial next batch and preserve the emitted snapshot.</summary>
    [Fact]
    public async Task SourceFault_ShouldPreserveEarlierReportAndDiscardPartialNextBatch()
    {
        var token = TestContext.Current.CancellationToken;
        var expected = new InvalidOperationException("source fault");
        int reads = 0, enumerations = 0, disposed = 0, starts = 0;
        async IAsyncEnumerable<int> Input([EnumeratorCancellation] CancellationToken ct = default)
        {
            enumerations++;
            try
            {
                await Task.CompletedTask;
                for (var index = 0; index < 5; index++)
                {
                    ct.ThrowIfCancellationRequested();
                    if (index == 3)
                        throw expected;
                    reads++;
                    yield return index;
                }
            }
            finally
            {
                disposed++;
            }
        }

        Task<Result<int>> Select(int row, CancellationToken _)
        {
            starts++;
            return Task.FromResult(Result<int>.Success(row));
        }

        await using var cursor = Input().TraverseBatchesAsync(Select, 2, 2, token).GetAsyncEnumerator(token);
        Assert.True(await cursor.MoveNextAsync());
        var first = cursor.Current;
        Assert.Equal(0L, first.Offset);
        Assert.Equal(2, reads);
        Assert.Equal(2, starts);
        Assert.Equal(0, disposed);

        var fault = await Assert.ThrowsAsync<InvalidOperationException>(() => cursor.MoveNextAsync().AsTask());
        Assert.Same(expected, fault);
        Assert.Equal(3, reads);
        Assert.Equal(2, starts);
        Assert.Equal(1, enumerations);
        Assert.Equal(1, disposed);
        Assert.Equal(2, first.Report.SuccessCount);
        Assert.Equal(new[] { 0, 1 }, first.Report.Results.Select(row =>
            row.TryGetValue(out var value) ? value : -1));
    }

    /// <summary>Invalid input is rejected before advancing the source.</summary>
    [Fact]
    public async Task InvalidArguments_ShouldFailWithoutReading()
    {
        var token = TestContext.Current.CancellationToken;
        var reads = 0;
        var source = Rows(2, () => reads++);
        await using var badBatch = source.BatchAsync(0, token).GetAsyncEnumerator(token);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => badBatch.MoveNextAsync().AsTask());
        await using var badDegree = source.TraverseBatchesAsync(
            static (value, _) => Task.FromResult(Result<int>.Success(value)), 1, 0, token).GetAsyncEnumerator(token);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => badDegree.MoveNextAsync().AsTask());
        await using var badSource = ResultTraversalExtensions.BatchAsync<int>(null!, 1, token).GetAsyncEnumerator(token);
        await Assert.ThrowsAsync<ArgumentNullException>(() => badSource.MoveNextAsync().AsTask());
        Func<int, CancellationToken, Task<Result<int>>>? missing = null;
        await using var badSelector = source.TraverseBatchesAsync(missing!, 1, cancellationToken: token).GetAsyncEnumerator(token);
        await Assert.ThrowsAsync<ArgumentNullException>(() => badSelector.MoveNextAsync().AsTask());
        Assert.Equal(0, reads);
    }

    /// <summary>Exceptions propagate without yielding an incomplete report or reading the next batch.</summary>
    [Fact]
    public async Task Fault_ShouldPropagateAndDispose()
    {
        var token = TestContext.Current.CancellationToken;
        int reads = 0, disposed = 0;
        var expected = new InvalidOperationException("projection failed");
        await using var cursor = Rows(5, () => reads++, () => disposed++)
            .TraverseBatchesAsync((int value, CancellationToken _) => value == 2
                ? Task.FromException<Result<int>>(expected)
                : Task.FromResult(Result<int>.Success(value)), 2, cancellationToken: token)
            .GetAsyncEnumerator(token);
        Assert.True(await cursor.MoveNextAsync());
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => cursor.MoveNextAsync().AsTask());
        Assert.Same(expected, failure);
        Assert.Equal(4, reads);
        Assert.Equal(1, disposed);
    }

    /// <summary>Large streaming imports retain only the current bounded report; record actual managed heap samples.</summary>
    [Theory]
    [InlineData(10_000)]
    [InlineData(100_000)]
    public async Task LargeImport_ShouldKeepBatchBoundIndependentOfInputSize(int count)
    {
        var token = TestContext.Current.CancellationToken;
        const int size = 128;
        var reads = 0;
        long processed = 0;
        var failures = 0;
        var peakReport = 0;
        var heapStart = GC.GetTotalMemory(forceFullCollection: true);
        var peakSample = heapStart;

        await foreach (var (offset, report) in Rows(count, () => reads++).TraverseBatchesAsync(
            static (value, _) => Task.FromResult(value % 10 == 0
                ? Result<int>.Failure(Error.Validation("BAD_ROW"))
                : Result<int>.Success(value)), size, 4, token))
        {
            Assert.Equal(processed, offset);
            peakReport = Math.Max(peakReport, report.ProcessedCount);
            processed += report.ProcessedCount;
            Assert.Equal(processed, (long)reads);
            failures += report.FailureCount;
            if (offset == 0 || (offset < count / 2 && processed >= count / 2) || processed == count)
                peakSample = Math.Max(peakSample, GC.GetTotalMemory(forceFullCollection: true));
        }

        Assert.Equal((long)count, processed);
        Assert.Equal(count / 10, failures);
        Assert.Equal(size, peakReport);
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Rows={count}; max report={peakReport}; managed heap start={heapStart} B; max sampled={peakSample} B.");
    }

    private static async IAsyncEnumerable<int> Rows(int count, Action? read = null, Action? dispose = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        try
        {
            for (var index = 0; index < count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                read?.Invoke();
                yield return index;
            }
        }
        finally
        {
            dispose?.Invoke();
        }
    }
}
