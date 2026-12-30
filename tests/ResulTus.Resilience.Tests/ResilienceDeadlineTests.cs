// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience.Tests;

/// <summary>Total operation budget, independent of per-attempt timeout and external cancellation.</summary>
public class ResilienceDeadlineTests
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Short = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(10);

    private static void AssertDeadline<T>(Result<T> result)
    {
        Assert.True(result.TryGetError(out var error));
        Assert.Equal(ResilienceErrors.DeadlineExceeded(), error);
        Assert.Equal(ErrorType.Timeout, error.Type);
        Assert.Equal(ResilienceErrors.DeadlineExceededCode, error.Code);
    }

    private static Task<T> Guard<T>(Task<T> task) =>
        task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

    /// <summary>Validates the supported timer range, additive options and immutable builder snapshot.</summary>
    [Fact]
    public async Task Deadline_ShouldValidateAndSnapshotOptions()
    {
        var clock = new TestTimeProvider();
        var builder = new ResiliencePolicyBuilder().WithTimeProvider(clock);
        Assert.Equal("deadline", Assert.Throws<ArgumentOutOfRangeException>(() => builder.Deadline(TimeSpan.Zero)).ParamName);
        Assert.Equal("deadline", Assert.Throws<ArgumentOutOfRangeException>(() => builder.Deadline(TimeSpan.FromTicks(-1))).ParamName);
        Assert.Equal("deadline", Assert.Throws<ArgumentOutOfRangeException>(() =>
            builder.Deadline(TimeSpan.FromMilliseconds(4_294_967_295))).ParamName);
        Assert.Same(builder, builder.Deadline(TimeSpan.FromMilliseconds(4_294_967_294)));
        var options = new ResilienceOptions { Deadline = Budget };
        var original = builder.Configure(options).Build();
        options.Deadline = Short;
        builder.Configure(options).Configure(new ResilienceOptions());
        var changed = builder.Build();

        Assert.True((await original.ExecuteValueTaskAsync(_ => ValueTask.FromResult(Result.Success()))).IsSuccess);
        Assert.True((await changed.ExecuteAsync(_ => Task.FromResult(Result.Success()))).IsSuccess);
        Assert.Equal(new[] { Budget, Short }, clock.RecordedDueTimes);
        Assert.Equal(0, clock.ActiveTimerCount);
        Assert.Equal("Resilience.DeadlineExceeded", ResilienceErrors.DeadlineExceededCode);
        Assert.NotEqual(ResilienceErrors.Timeout(), ResilienceErrors.DeadlineExceeded());
    }

    /// <summary>Monotonic expiration before the first admission cannot start the operation.</summary>
    [Fact]
    public async Task Deadline_ShouldRejectBeforeFirstAttemptEvenBeforeTimerCallback()
    {
        var clock = new TestTimeProvider();
        clock.BeforeTimerReturns = () => clock.AdvanceTimestamp(Budget);
        var calls = 0;
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).Deadline(Budget).Build();

        AssertDeadline(await policy.ExecuteValueTaskAsync(_ =>
        {
            calls++;
            return ValueTask.FromResult(Result<int>.Success(1));
        }));

        Assert.Equal(0, calls);
        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>A late success or failure is discarded at the exact monotonic boundary without classification.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Deadline_ShouldRejectLateResultBeforeTimerCallback(bool success)
    {
        var clock = new TestTimeProvider();
        var classifications = 0;
        var retries = 0;
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock)
            .Deadline(Budget).Retry(3, TimeSpan.Zero)
            .WithTransientClassifier(_ => { classifications++; return true; })
            .OnRetry(_ => retries++).Build();

        AssertDeadline(await policy.ExecuteValueTaskAsync(_ =>
        {
            clock.AdvanceTimestamp(Budget);
            return ValueTask.FromResult(success ? Result<int>.Success(1) : Result<int>.Failure(Error.Timeout("local")));
        }));

        Assert.Equal(0, classifications);
        Assert.Equal(0, retries);
        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>UTC corrections alone do not consume the monotonic budget.</summary>
    [Fact]
    public async Task Deadline_ShouldIgnoreWallClockChanges()
    {
        var clock = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).Deadline(Budget).Build();
        var result = await policy.ExecuteValueTaskAsync(_ =>
        {
            clock.AdjustUtc(TimeSpan.FromDays(3));
            clock.AdvanceTimestamp(Short);
            return ValueTask.FromResult(Result<int>.Success(42));
        });

        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(42, value);
        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>A total budget caps backoff, even with multiple retries remaining.</summary>
    [Fact]
    public async Task Deadline_ShouldCapBackoffAndStopBeforeNextAttempt()
    {
        var clock = new TestTimeProvider();
        var calls = 0;
        var retries = new List<RetryAttempt>();
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock)
            .Deadline(Budget).Retry(3, Long).OnRetry(retries.Add).Build();
        var running = policy.ExecuteValueTaskAsync(_ =>
        {
            calls++;
            return ValueTask.FromResult(Result<int>.Failure(Error.Timeout("local")));
        }).AsTask();

        Assert.Equal(1, calls);
        Assert.Equal(Budget, Assert.Single(retries).Delay);
        Assert.Equal(new[] { Budget, Budget }, clock.RecordedDueTimes);
        clock.Advance(Budget);
        AssertDeadline(await Guard(running));

        Assert.Equal(1, calls);
        Assert.Single(retries);
        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>Expiration while queued releases the waiter and consumes no physical execution.</summary>
    [Fact]
    public async Task Deadline_ShouldCancelRateLimitQueueAndFreeSlot()
    {
        var clock = new TestTimeProvider();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock)
            .Deadline(Budget).RateLimit(1, Long, queueLimit: 1).Build();
        ValueTask<Result<int>> Run() => policy.ExecuteValueTaskAsync(_ =>
        {
            calls++;
            return ValueTask.FromResult(Result<int>.Success(calls));
        });

        Assert.True((await Run()).IsSuccess);
        var queued = Run().AsTask();
        Assert.False(queued.IsCompleted);
        clock.Advance(Budget);
        AssertDeadline(await Guard(queued));
        Assert.Equal(1, calls);
        Assert.Equal(0, clock.ActiveTimerCount);

        // At t=6 the queue is free, the existing window still closes at t=10 and the new
        // deadline is t=11. This also distinguishes a released slot from fail-fast rejection.
        clock.Advance(TimeSpan.FromSeconds(1));
        var replacement = Run().AsTask();
        Assert.False(replacement.IsCompleted);
        clock.Advance(TimeSpan.FromSeconds(4));
        Assert.True((await Guard(replacement)).IsSuccess);
        Assert.Equal(2, calls);
        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>A copy delayed past the deadline cannot start and a non-cooperative peer is not claimed to have stopped.</summary>
    [Fact]
    public async Task Deadline_ShouldStopBeforeHedgedCopy()
    {
        var clock = new TestTimeProvider();
        var pending = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock)
            .Deadline(Budget).Hedge(3, Long).Retry(2, TimeSpan.Zero).Build();

        var running = policy.ExecuteAsync<int>(_ => { calls++; return pending.Task; }).AsTask();
        Assert.Equal(1, calls);
        Assert.Equal(new[] { Budget, Budget }, clock.RecordedDueTimes);
        try
        {
            clock.Advance(Budget);
            AssertDeadline(await Guard(running));
            Assert.Equal(1, calls);
            Assert.False(pending.Task.IsCompleted);
            pending.SetException(new InvalidOperationException("late copy failure"));
        }
        finally
        {
            pending.TrySetResult(Result<int>.Success(0));
        }

        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>The deadline cancels waiting without claiming asynchronous work completed.</summary>
    [Fact]
    public async Task Deadline_ShouldStopWaitingAndObserveLateFault()
    {
        var clock = new TestTimeProvider();
        var pending = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).Deadline(Budget).Build();
        CancellationToken physicalToken = default;
        var running = policy.ExecuteAsync<int>(token => { physicalToken = token; return pending.Task; }).AsTask();

        try
        {
            clock.Advance(Budget);
            AssertDeadline(await Guard(running));
            Assert.True(physicalToken.IsCancellationRequested);
            Assert.False(pending.Task.IsCompleted);
            pending.SetException(new InvalidOperationException("late completion"));
        }
        finally
        {
            pending.TrySetResult(Result<int>.Success(0));
        }

        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>Local timeout retains its code and retry classification when it occurs before the deadline.</summary>
    [Fact]
    public async Task Deadline_ShouldPreservePerAttemptTimeoutAndRetry()
    {
        var clock = new TestTimeProvider();
        var pending = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var retries = new List<RetryAttempt>();
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock)
            .Deadline(Budget).Timeout(Short).Retry(2, TimeSpan.Zero).OnRetry(retries.Add).Build();
        var running = policy.ExecuteAsync<int>(_ => ++calls == 1
            ? pending.Task : Task.FromResult(Result<int>.Success(42))).AsTask();

        try
        {
            clock.Advance(Short);
            var result = await Guard(running);
            Assert.True(result.TryGetValue(out var value));
            Assert.Equal(42, value);
            Assert.Equal(2, calls);
            Assert.Equal<Error?>(ResilienceErrors.Timeout(), Assert.Single(retries).Error);
            Assert.Equal(new[] { Budget, Short, Short }, clock.RecordedDueTimes);
        }
        finally
        {
            pending.TrySetResult(Result<int>.Success(0));
        }

        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>Equal local and total timers produce one terminal typed policy error instead of another retry.</summary>
    [Fact]
    public async Task Deadline_ShouldWinAgainstSimultaneousLocalTimeoutAndMapOnce()
    {
        var clock = new TestTimeProvider();
        var pending = new TaskCompletionSource<Result<int, string?>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var mapped = new List<Error>();
        var classifierCalls = 0;
        var calls = 0;
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock)
            .Deadline(Budget).Timeout(Budget).Retry(4, TimeSpan.Zero).Build();
        var running = policy.ExecuteAsync<int, string?>(_ => { calls++; return pending.Task; },
            error => { mapped.Add(error); return null; },
            _ => { classifierCalls++; return true; }).AsTask();

        try
        {
            clock.Advance(Budget);
            var result = await Guard(running);
            Assert.True(result.TryGetError(out var error));
            Assert.Null(error);
            Assert.Equal(ResilienceErrors.DeadlineExceeded(), Assert.Single(mapped));
            Assert.Equal(1, calls);
            Assert.Equal(0, classifierCalls);
        }
        finally
        {
            pending.TrySetResult(Result<int, string?>.Success(0));
        }

        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>Caller cancellation wins if already visible when deadline expiration is published.</summary>
    [Fact]
    public async Task Deadline_ShouldGiveCallerCancellationPrecedence()
    {
        var clock = new TestTimeProvider();
        using var caller = new CancellationTokenSource();
        var pending = new TaskCompletionSource<Result<int, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var mapped = 0;
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).Deadline(Budget).Build();

        var running = policy.ExecuteAsync<int, string>(_ => pending.Task,
            _ => { mapped++; return "error"; }, cancellationToken: caller.Token).AsTask();
        try
        {
            clock.Advance(Budget, beforeFire: caller.Cancel);
            var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Guard(running));
            Assert.Equal(caller.Token, exception.CancellationToken);
            Assert.Equal(0, mapped);
        }
        finally
        {
            pending.TrySetResult(Result<int, string>.Success(0));
        }

        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>A canceled caller before admission starts neither timer nor physical work.</summary>
    [Fact]
    public async Task Deadline_ShouldNotCreateTimerForPreCanceledCaller()
    {
        var clock = new TestTimeProvider();
        using var caller = new CancellationTokenSource();
        caller.Cancel();
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).Deadline(Budget).Build();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => policy.ExecuteValueTaskAsync(
            _ => throw new InvalidOperationException("must not start"), caller.Token).AsTask());
        Assert.Empty(clock.RecordedDueTimes);
    }

    /// <summary>Unit and typed ValueTask entry points map the same deadline without retry.</summary>
    [Fact]
    public async Task Deadline_ShouldApplyToUnitAndTypedValueTask()
    {
        var clock = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).Deadline(Budget).Build();

        var unit = await policy.ExecuteValueTaskAsync(_ =>
        {
            clock.AdvanceTimestamp(Budget);
            return ValueTask.FromResult(Result.Success());
        });
        Assert.True(unit.TryGetError(out var unitError));
        Assert.Equal(ResilienceErrors.DeadlineExceeded(), unitError);

        var typed = await policy.ExecuteValueTaskAsync<int, Error>(_ =>
        {
            clock.AdvanceTimestamp(Budget);
            return ValueTask.FromResult(Result<int, Error>.Success(1));
        }, error => error);
        Assert.True(typed.TryGetError(out var typedError));
        Assert.Equal(ResilienceErrors.DeadlineExceeded(), typedError);
        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>A timed-out half-open probe is released without recording a synthetic breaker failure.</summary>
    [Fact]
    public async Task Deadline_ShouldReleaseHalfOpenCircuitProbe()
    {
        var clock = new TestTimeProvider();
        var pending = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).Deadline(Budget)
            .CircuitBreaker(1, Short).Build();

        Assert.True((await policy.ExecuteValueTaskAsync(_ =>
            ValueTask.FromResult(Result<int>.Failure(Error.Timeout("local"))))).IsFailure);
        clock.Advance(Short);
        var probe = policy.ExecuteAsync<int>(_ => pending.Task).AsTask();
        try
        {
            clock.Advance(Budget);
            AssertDeadline(await Guard(probe));
            Assert.True((await policy.ExecuteValueTaskAsync(_ => ValueTask.FromResult(Result<int>.Success(1)))).IsSuccess);
        }
        finally
        {
            pending.TrySetResult(Result<int>.Success(0));
        }

        Assert.Equal(0, clock.ActiveTimerCount);
    }

    /// <summary>Unrelated operation exceptions and cancellation remain exceptional.</summary>
    [Fact]
    public async Task Deadline_ShouldPropagateUnrelatedExceptions()
    {
        var clock = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).Deadline(Budget).Build();
        var expected = new InvalidOperationException("operation failure");
        var observed = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            policy.ExecuteAsync<int>(_ => Task.FromException<Result<int>>(expected)).AsTask());
        Assert.Same(expected, observed);
        var cancellation = new OperationCanceledException("operation cancellation");
        var observedCancellation = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            policy.ExecuteAsync<int>(_ => Task.FromException<Result<int>>(cancellation)).AsTask());
        Assert.Same(cancellation, observedCancellation);
        Assert.Equal(0, clock.ActiveTimerCount);
    }
}
