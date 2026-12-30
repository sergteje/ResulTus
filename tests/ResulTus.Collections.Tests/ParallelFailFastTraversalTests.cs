// Copyright (c) ResulTus. All rights reserved.

using System.Runtime.CompilerServices;

namespace ResulTus.Collections.Tests;

/// <summary>Observable admission, ordered outcomes and cleanup for opt-in parallel fail-fast traversal.</summary>
public sealed class ParallelFailFastTraversalTests
{
    /// <summary>Boundary sizes and duplicate rows preserve successful input order.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    public async Task Success_ShouldPreserveOrderAndOwnSnapshot(int count)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new TestRows(count);
        var result = await source.Read().TraverseParallelFailFastAsync(
            static (index, _) => Task.FromResult(Result<int>.Success(index % 2)), 3, token);

        Assert.True(result.TryGetValue(out var values));
        Assert.Equal(Enumerable.Range(0, count).Select(i => i % 2), values);
        Assert.Equal(count, source.ReadCount);
        Assert.Equal(1, source.DisposeCount);
        if (count != 0)
        {
            Assert.Throws<NotSupportedException>(() => ((IList<int>)values!)[0] = 100);
        }
    }

    /// <summary>A nullable success remains an actual success, not an internal stop marker.</summary>
    [Fact]
    public async Task Success_ShouldPreserveNullablePayload()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new TestRows(2);
        var result = await source.Read().TraverseParallelFailFastAsync(static (index, _) => Task.FromResult(
            Result<string?, string>.Success(index == 0 ? null : "row")), 2, token);

        Assert.True(result.TryGetValue(out var values));
        Assert.Equal(new string?[] { null, "row" }, values);
        Assert.Equal(1, source.DisposeCount);
    }

    /// <summary>Synchronous first or middle failure stops before another source read; collect remains unchanged.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public async Task Failure_ShouldStopAdmissionWithoutChangingCollect(int failedIndex)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new TestRows(10);
        Task<Result<int, string?>> Select(int index, CancellationToken _) => Task.FromResult(
            index >= failedIndex ? Result<int, string?>.Failure(null) : Result<int, string?>.Success(index));

        var result = await source.Read().TraverseParallelFailFastAsync(Select, 4, token);
        Assert.True(result.TryGetError(out var error));
        Assert.Null(error);
        Assert.Equal(failedIndex + 1, source.ReadCount);
        Assert.Equal(1, source.DisposeCount);

        var collect = await new TestRows(10).Read().TraverseParallelAsync(Select, 4, token);
        Assert.Equal(10, collect.ProcessedCount);
        Assert.Equal(10 - failedIndex, collect.FailureCount);
    }

    /// <summary>An out-of-order successful sliding window bounds active projections and reads.</summary>
    [Fact]
    public async Task Success_ShouldBoundReadAheadAndOrderOutOfOrderCompletions()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new TestRows(4);
        var started = Gates(4);
        var gates = ResultGates(4);
        var active = 0;
        var peak = 0;
        async Task<Result<int, string?>> Select(int index, CancellationToken ct)
        {
            peak = Math.Max(peak, Interlocked.Increment(ref active));
            started[index].SetResult();
            try
            {
                return await gates[index].Task.WaitAsync(ct);
            }
            finally
            {
                Interlocked.Decrement(ref active);
            }
        }

        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        var traversal = source.Read().TraverseParallelFailFastAsync(Select, 2, cancel.Token);
        try
        {
            await started[1].Task.WaitAsync(token);
            Assert.Equal(2, source.ReadCount);
            gates[1].SetResult(Result<int, string?>.Success(20));
            await started[2].Task.WaitAsync(token);
            Assert.Equal(3, source.ReadCount);
            gates[2].SetResult(Result<int, string?>.Success(20));
            await started[3].Task.WaitAsync(token);
            Assert.Equal(4, source.ReadCount);
            gates[3].SetResult(Result<int, string?>.Success(30));
            gates[0].SetResult(Result<int, string?>.Success(10));
            var result = await traversal;
            Assert.True(result.TryGetValue(out var values));
            Assert.Equal(new[] { 10, 20, 20, 30 }, values);
            Assert.Equal(2, peak);
            Assert.Equal(0, active);
            Assert.Equal(1, source.DisposeCount);
        }
        finally
        {
            cancel.Cancel();
            foreach (var gate in gates)
            {
                gate.TrySetCanceled(cancel.Token);
            }
            try { await traversal; }
            catch (OperationCanceledException) { }
        }
    }

    /// <summary>First observed failure signals stopped work, but lower-index noncooperative failure wins after drain.</summary>
    [Fact]
    public async Task Failure_ShouldDrainAndSelectLowestActualFailure()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new TestRows(10);
        var started = Gates(3);
        var gates = ResultGates(3);
        var signaled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var drained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopWitness = default(CancellationTokenRegistration);
        async Task<Result<int, string?>> Select(int index, CancellationToken ct)
        {
            started[index].SetResult();
            if (index == 1)
            {
                try
                {
                    stopWitness = ct.Register(() => signaled.TrySetResult());
                    return await gates[index].Task.WaitAsync(ct);
                }
                finally
                {
                    drained.TrySetResult();
                }
            }

            // Indices 0 and 2 intentionally ignore the internal stop signal.
            return await gates[index].Task;
        }

        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        var traversal = source.Read().TraverseParallelFailFastAsync(Select, 3, cancel.Token);
        try
        {
            await started[2].Task.WaitAsync(token);
            gates[2].SetResult(Result<int, string?>.Failure("higher"));
            await signaled.Task.WaitAsync(token);
            await drained.Task.WaitAsync(token);
            Assert.False(traversal.IsCompleted);
            Assert.Equal(3, source.ReadCount);
            Assert.Equal(0, source.DisposeCount);
            gates[0].SetResult(Result<int, string?>.Failure(null));
            var result = await traversal;
            Assert.True(result.TryGetError(out var error));
            Assert.Null(error);
            Assert.Equal(3, source.ReadCount);
            Assert.Equal(1, source.DisposeCount);
        }
        finally
        {
            cancel.Cancel();
            foreach (var gate in gates)
            {
                gate.TrySetCanceled(cancel.Token);
            }
            try { await traversal; }
            catch (OperationCanceledException) { }
            finally { stopWitness.Dispose(); }
        }
    }

    /// <summary>A pending source read may finish or honor stop, but its element is never admitted.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Failure_ShouldStopPendingSourceRead(bool cooperative)
    {
        var token = TestContext.Current.CancellationToken;
        var enteredRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failed = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var signaled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var starts = 0;
        var disposed = 0;
        var stopWitness = default(CancellationTokenRegistration);
        async IAsyncEnumerable<int> Input([EnumeratorCancellation] CancellationToken ct = default)
        {
            try
            {
                yield return 0;
                stopWitness = ct.Register(() => signaled.TrySetResult());
                enteredRead.SetResult();
                if (cooperative)
                {
                    await next.Task.WaitAsync(ct);
                }
                else
                {
                    await next.Task;
                }
                yield return 1;
            }
            finally
            {
                disposed++;
            }
        }

        Task<Result<int>> Select(int _, CancellationToken ct)
        {
            starts++;
            return failed.Task;
        }
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        var traversal = Input().TraverseParallelFailFastAsync(Select, 2, cancel.Token);
        try
        {
            await enteredRead.Task.WaitAsync(token);
            var expected = Error.Validation("BAD_ROW");
            failed.SetResult(Result<int>.Failure(expected));
            await signaled.Task.WaitAsync(token);
            next.TrySetResult();
            var result = await traversal;
            Assert.False(result.TryGetValue(out _, out var error));
            Assert.Equal(expected, error);
            Assert.Equal(1, starts);
            Assert.Equal(1, disposed);
        }
        finally
        {
            cancel.Cancel();
            next.TrySetResult();
            failed.TrySetCanceled(cancel.Token);
            try { await traversal; }
            catch (OperationCanceledException) { }
            finally { stopWitness.Dispose(); }
        }
    }

    /// <summary>Independent cancellation or genuine error from already admitted work supersedes functional failure.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failure_ShouldPropagateIndependentFaultAfterStop(bool independentCancellation)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new TestRows(5);
        var started = Gates(2);
        var gates = ResultGates(2);
        var signaled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var unrelated = new CancellationTokenSource();
        unrelated.Cancel();
        Exception expected = independentCancellation
            ? new OperationCanceledException(unrelated.Token)
            : new InvalidOperationException("projection failed");
        async Task<Result<int, string?>> Select(int index, CancellationToken ct)
        {
            using var registration = ct.Register(() => signaled.TrySetResult());
            started[index].SetResult();
            return await gates[index].Task;
        }

        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        var traversal = source.Read().TraverseParallelFailFastAsync(Select, 2, cancel.Token);
        try
        {
            await started[1].Task.WaitAsync(token);
            gates[0].SetResult(Result<int, string?>.Failure("functional"));
            await signaled.Task.WaitAsync(token);
            gates[1].SetException(expected);
            var observed = await Record.ExceptionAsync(async () => await traversal);
            Assert.Same(expected, observed);
            Assert.Equal(2, source.ReadCount);
            Assert.Equal(1, source.DisposeCount);
        }
        finally
        {
            cancel.Cancel();
            foreach (var gate in gates)
            {
                gate.TrySetCanceled(cancel.Token);
            }
            await Record.ExceptionAsync(async () => await traversal);
        }
    }

    /// <summary>Caller cancellation wins even after functional stop and before a genuine late fault.</summary>
    [Fact]
    public async Task CallerCancellation_ShouldWinAndDrain()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new TestRows(4);
        var gates = ResultGates(2);
        var started = Gates(2);
        var signaled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<Result<int, string?>> Select(int index, CancellationToken ct)
        {
            using var registration = ct.Register(() => signaled.TrySetResult());
            started[index].SetResult();
            return await gates[index].Task;
        }
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        var traversal = source.Read().TraverseParallelFailFastAsync(Select, 2, cancel.Token);
        try
        {
            await started[1].Task.WaitAsync(token);
            gates[0].SetResult(Result<int, string?>.Failure("functional"));
            await signaled.Task.WaitAsync(token);
            cancel.Cancel();
            gates[1].SetException(new InvalidOperationException("late"));
            var observed = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await traversal);
            Assert.Equal(cancel.Token, observed.CancellationToken);
            Assert.Equal(2, source.ReadCount);
            Assert.Equal(1, source.DisposeCount);
        }
        finally
        {
            cancel.Cancel();
            foreach (var gate in gates)
            {
                gate.TrySetCanceled(cancel.Token);
            }
            await Record.ExceptionAsync(async () => await traversal);
        }
    }

    /// <summary>Source faults and cancellation callback faults remain exceptions, not invented errors.</summary>
    [Fact]
    public async Task GenuineExceptions_ShouldPropagate()
    {
        var token = TestContext.Current.CancellationToken;
        var expected = new InvalidOperationException("source fault");
        var source = new TestRows(4, expected);
        var observed = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await source.Read().TraverseParallelFailFastAsync(
                static (index, _) => Task.FromResult(Result<int>.Success(index)), 2, token));
        Assert.Same(expected, observed);
        Assert.Equal(1, source.DisposeCount);

        var callbackSource = new TestRows(4);
        var registration = default(CancellationTokenRegistration);
        try
        {
            var callback = await Assert.ThrowsAsync<AggregateException>(async () =>
                await callbackSource.Read().TraverseParallelFailFastAsync((_, ct) =>
                {
                    registration = ct.Register(() => throw expected);
                    return Task.FromResult(Result<int>.Failure(Error.Validation("bad")));
                }, 1, token));
            Assert.Same(expected, Assert.Single(callback.InnerExceptions));
            Assert.Equal(1, callbackSource.DisposeCount);
        }
        finally
        {
            registration.Dispose();
        }
    }

    /// <summary>Invalid arguments and pre-cancellation do not touch the source.</summary>
    [Fact]
    public async Task InvalidArguments_ShouldNotEnumerate()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new TestRows(4);
        Func<int, CancellationToken, Task<Result<int, string>>> select = static (index, _) =>
            Task.FromResult(Result<int, string>.Success(index));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await source.Read().TraverseParallelFailFastAsync(select, 0, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await ((IAsyncEnumerable<int>)null!).TraverseParallelFailFastAsync(select, 2, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await source.Read().TraverseParallelFailFastAsync((Func<int, CancellationToken, Task<Result<int, string>>>)null!, 2, token));
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await source.Read().TraverseParallelFailFastAsync(select, 2, cancel.Token));
        Assert.Equal(0, source.ReadCount);
        Assert.Equal(0, source.DisposeCount);
    }

    /// <summary>A synthetic import stops reading after its first synchronous malformed row.</summary>
    [Fact]
    public async Task Import_ShouldNotReadRemainingRowsAfterFunctionalFailure()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new TestRows(100_000);
        var result = await source.Read().TraverseParallelFailFastAsync(static (row, _) => Task.FromResult(
            row == 4_096 ? Result<int>.Failure(Error.Validation("INVALID_ROW")) : Result<int>.Success(row)), 16, token);

        Assert.False(result.TryGetValue(out _, out var error));
        Assert.Equal(Error.Validation("INVALID_ROW"), error);
        Assert.Equal(4_097, source.ReadCount);
        Assert.Equal(1, source.DisposeCount);
    }

    private static TaskCompletionSource[] Gates(int count) => Enumerable.Range(0, count)
        .Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();

    private static TaskCompletionSource<Result<int, string?>>[] ResultGates(int count) => Enumerable.Range(0, count)
        .Select(_ => new TaskCompletionSource<Result<int, string?>>(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();

    private sealed class TestRows(int count, Exception? fault = null)
    {
        public int ReadCount { get; private set; }

        public int DisposeCount { get; private set; }

        public async IAsyncEnumerable<int> Read([EnumeratorCancellation] CancellationToken ct = default)
        {
            try
            {
                await Task.CompletedTask;
                for (var i = 0; i < count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    if (i == 1 && fault is not null)
                    {
                        throw fault;
                    }
                    ReadCount++;
                    yield return i;
                }
            }
            finally
            {
                DisposeCount++;
            }
        }
    }
}
