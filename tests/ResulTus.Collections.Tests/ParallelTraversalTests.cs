// Copyright (c) ResulTus. All rights reserved.

using System.Runtime.CompilerServices;

namespace ResulTus.Collections.Tests;

/// <summary>Exercises bounded parallel traversal, stable ordering and cleanup.</summary>
public class ParallelTraversalTests
{
    /// <summary>A bounded sliding window allows out-of-order completion without changing source indexes.</summary>
    [Fact]
    public async Task Parallel_ShouldBoundReadAheadAndPreserveOrder()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var source = new TestSource(4);
        var started = Enumerable.Range(0, 4).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        var gates = Enumerable.Range(0, 4).Select(_ => new TaskCompletionSource<Result<int, string?>>(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        var active = 0;
        var peak = 0;
        async Task<Result<int, string?>> Select(int index, CancellationToken token)
        {
            var count = Interlocked.Increment(ref active);
            // Selector invocations are serialized by the producer; completions only decrement.
            peak = Math.Max(peak, count);
            started[index].SetResult();
            try
            {
                return await gates[index].Task.WaitAsync(token);
            }
            finally
            {
                Interlocked.Decrement(ref active);
            }
        }

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var traversal = source.Rows().TraverseParallelAsync(Select, 2, stop.Token);
        try
        {
            await started[1].Task.WaitAsync(cancellation);
            Assert.Equal(2, source.ReadCount);
            Assert.Equal(2, peak);
            Assert.False(traversal.IsCompleted);
            gates[1].SetResult(Result<int, string?>.Failure(null));
            await started[2].Task.WaitAsync(cancellation);
            Assert.Equal(3, source.ReadCount);
            gates[2].SetResult(Result<int, string?>.Success(2));
            await started[3].Task.WaitAsync(cancellation);
            gates[3].SetResult(Result<int, string?>.Failure("last"));
            gates[0].SetResult(Result<int, string?>.Success(0));

            var report = await traversal;
            Assert.Equal(4, report.ProcessedCount);
            Assert.Equal(2, report.SuccessCount);
            Assert.Equal(2, report.FailureCount);
            Assert.Equal(0, active);
            Assert.Equal(2, peak);
            Assert.Equal(1, source.DisposeCount);
            Assert.True(report.Results[0].TryGetValue(out var first));
            Assert.Equal(0, first);
            Assert.True(report.Results[1].TryGetError(out var error));
            Assert.Null(error);
            Assert.True(report.Results[2].TryGetValue(out var third));
            Assert.Equal(2, third);
            Assert.True(report.Results[3].TryGetError(out var last));
            Assert.Equal("last", last);
        }
        finally
        {
            stop.Cancel();
            // Always release the test gates, even when an assertion fails.
            foreach (var gate in gates)
            {
                gate.TrySetCanceled(stop.Token);
            }
            try
            {
                await traversal;
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    /// <summary>Value-tier collection and degree one keep every outcome, and empty input is neutral.</summary>
    [Fact]
    public async Task Parallel_ValueTierAndEmpty_ShouldCollect()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var source = new TestSource(3);
        var report = await source.Rows().TraverseParallelAsync(
            static (index, _) => Task.FromResult(index == 1
                ? Result<int>.Failure(Error.Validation("bad"))
                : Result<int>.Success(index)), 1, cancellation);

        Assert.Equal(3, report.ProcessedCount);
        Assert.Equal(2, report.SuccessCount);
        Assert.Equal(1, report.FailureCount);
        Assert.True(report.Results[1].IsFailure);
        Assert.Equal(1, source.DisposeCount);

        var empty = new TestSource(0);
        var emptyReport = await empty.Rows().TraverseParallelAsync(
            static (index, _) => Task.FromResult(Result<int, string>.Success(index)), 2, cancellation);
        Assert.Empty(emptyReport.Results);
        Assert.Equal(1, empty.DisposeCount);
    }

    /// <summary>A failing selector cancels its cooperative peers, drains them before returning and disposes the source.</summary>
    [Fact]
    public async Task Parallel_SelectorException_ShouldCancelAndDrain()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var source = new TestSource(4);
        var bothStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var peerFinished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new InvalidOperationException("selector failed");

        async Task<Result<int, string>> Select(int index, CancellationToken token)
        {
            if (index == 0)
            {
                await bothStarted.Task.WaitAsync(token);
                throw failure;
            }
            bothStarted.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return Result<int, string>.Success(index);
            }
            finally
            {
                peerFinished.TrySetResult();
            }
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => source.Rows().TraverseParallelAsync(Select, 2, cancellation));
        Assert.Same(failure, error);
        Assert.True(peerFinished.Task.IsCompletedSuccessfully);
        Assert.Equal(2, source.ReadCount);
        Assert.Equal(1, source.DisposeCount);
    }

    /// <summary>A source exception stops and drains already-started work while preserving the original exception.</summary>
    [Fact]
    public async Task Parallel_SourceException_ShouldCancelAndDrain()
    {
        var sourceFailure = new InvalidOperationException("source failed");
        var source = new TestSource(3, failAt: 1, failure: sourceFailure);
        var finished = false;
        async Task<Result<int, string>> Select(int index, CancellationToken token)
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return Result<int, string>.Success(index);
            }
            finally
            {
                finished = true;
            }
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => source.Rows().TraverseParallelAsync(Select, 3, TestContext.Current.CancellationToken));
        Assert.Same(sourceFailure, error);
        Assert.True(finished);
        Assert.Equal(1, source.ReadCount);
        Assert.Equal(1, source.DisposeCount);
    }

    /// <summary>Caller cancellation stops admission and waits for work that ignores cancellation.</summary>
    [Fact]
    public async Task Parallel_CallerCancellation_ShouldDrainStartedTasks()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var source = new TestSource(4);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;
        async Task<Result<int, string>> Select(int index, CancellationToken _)
        {
            Interlocked.Increment(ref started);
            await release.Task;
            return Result<int, string>.Success(index);
        }

        var operation = source.Rows().TraverseParallelAsync(Select, 2, cancellation.Token);
        Assert.Equal(2, started);
        cancellation.Cancel();
        Assert.False(operation.IsCompleted);
        release.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        Assert.Equal(2, started);
        Assert.Equal(2, source.ReadCount);
        Assert.Equal(1, source.DisposeCount);
    }

    /// <summary>Invalid degrees, null arguments and pre-cancellation do not start enumeration.</summary>
    [Fact]
    public async Task Parallel_InvalidArguments_ShouldNotEnumerate()
    {
        var source = new TestSource(2);
        var cancellation = TestContext.Current.CancellationToken;
        Func<int, CancellationToken, Task<Result<int, string>>> select = static (index, _) => Task.FromResult(Result<int, string>.Success(index));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => source.Rows().TraverseParallelAsync(select, 0, cancellation));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => source.Rows().TraverseParallelAsync(select, -1, cancellation));
        await Assert.ThrowsAsync<ArgumentNullException>(() => ((IAsyncEnumerable<int>)null!).TraverseParallelAsync(select, 2, cancellation));
        await Assert.ThrowsAsync<ArgumentNullException>(() => source.Rows().TraverseParallelAsync<int, int, string>(null!, 2, cancellation));
        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.Rows().TraverseParallelAsync(select, 2, cancelled.Token));
        Assert.Equal(0, source.ReadCount);
    }

    /// <summary>A selector fault cancels a source blocked in its next asynchronous read.</summary>
    [Fact]
    public async Task Parallel_SelectorFaultDuringRead_ShouldReleaseSource()
    {
        var waitingForNext = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new InvalidOperationException("selector failed during source read");
        var disposed = false;

        async IAsyncEnumerable<int> Rows([EnumeratorCancellation] CancellationToken token = default)
        {
            try
            {
                yield return 0;
                waitingForNext.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            finally
            {
                disposed = true;
            }
        }

        async Task<Result<int, string>> Select(int _, CancellationToken token)
        {
            await waitingForNext.Task.WaitAsync(token);
            throw failure;
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Rows().TraverseParallelAsync(Select, 2, TestContext.Current.CancellationToken));

        Assert.Same(failure, error);
        Assert.True(disposed);
    }

    private sealed class TestSource(int count, int failAt = -1, Exception? failure = null)
    {
        public int ReadCount { get; private set; }

        public int DisposeCount { get; private set; }

        public async IAsyncEnumerable<int> Rows([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            try
            {
                for (var index = 0; index < count; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (index == failAt)
                    {
                        throw failure!;
                    }
                    ReadCount++;
                    yield return index;
                }
            }
            finally
            {
                DisposeCount++;
            }
        }
    }
}
