// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Resilience.Tests;

namespace ResulTus.Workflow.Tests;

/// <summary>Opt-in exceptional compensation and original termination preservation.</summary>
public class ExceptionalCompensationTests
{
    /// <summary>GIVEN completed nested steps, WHEN a later step throws, THEN rollback uses the last successful state.</summary>
    [Fact]
    public async Task ExceptionInBranch_ShouldCompensateInReverseAndRethrowOriginal()
    {
        var original = new InvalidOperationException("primary");
        var seen = new List<string>();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 1), s =>
            {
                seen.Add($"outer:{s}");
                return Result.Success();
            })
            .When(_ => true, branch => branch
                .ThenCompensated(s => Result<int>.Success(s + 2), s =>
                {
                    seen.Add($"inner:{s}");
                    return Result.Success();
                })
                .Then(_ => throw original))
            .Recover((_, _) => throw new InvalidOperationException("recovery must not run"))
            .CompensateOnExceptionalTermination(TimeSpan.FromMinutes(1))
            .Build();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(async () => { await workflow.ExecuteAsync(10, TestContext.Current.CancellationToken); });
        thrown.Should().BeSameAs(original);
        seen.Should().Equal("inner:13", "outer:13");
    }

    /// <summary>GIVEN caller cancellation, WHEN cleanup runs, THEN its token is independent and the original cancellation propagates.</summary>
    [Fact]
    public async Task CancellationAfterLastStep_ShouldUseIndependentCleanupToken()
    {
        using var caller = new CancellationTokenSource();
        var cleanupCalls = 0;
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(
                (_, _) =>
                {
                    caller.Cancel();
                    return Task.FromResult(Result<int>.Success(1));
                },
                (_, token) =>
                {
                    token.CanBeCanceled.Should().BeTrue();
                    token.Should().NotBe(caller.Token);
                    token.IsCancellationRequested.Should().BeFalse();
                    cleanupCalls++;
                    return Task.FromResult(Result.Success());
                })
            .CompensateOnExceptionalTermination(TimeSpan.FromMinutes(1))
            .Build();

        var thrown = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => { await workflow.ExecuteAsync(0, caller.Token); });
        thrown.CancellationToken.Should().Be(caller.Token);
        cleanupCalls.Should().Be(1);
    }

    /// <summary>GIVEN failing compensations and observer, WHEN unwinding, THEN the primary exception cannot be replaced.</summary>
    [Fact]
    public async Task CompensationFailures_ShouldBeReportedAndOriginalRethrown()
    {
        var original = new InvalidOperationException("primary");
        var compensationException = new ArgumentException("compensation");
        var reported = new List<(Exception Original, Error? Error, Exception? Failure)>();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 1), _ => Result.Failure(Error.Failure("UNDO")))
            .ThenCompensated(s => Result<int>.Success(s + 1), _ => throw compensationException)
            .Then(_ => throw original)
            .CompensateOnExceptionalTermination(TimeSpan.FromMinutes(1), (primary, error, failure) =>
            {
                reported.Add((primary, error, failure));
                throw new InvalidOperationException("observer");
            })
            .Build();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(async () => { await workflow.ExecuteAsync(0, TestContext.Current.CancellationToken); });
        thrown.Should().BeSameAs(original);
        reported.Should().HaveCount(2);
        reported[0].Original.Should().BeSameAs(original);
        reported[0].Failure.Should().BeSameAs(compensationException);
        reported[0].Error.Should().BeNull();
        reported[1].Original.Should().BeSameAs(original);
        reported[1].Error.Should().Be(Error.Failure("UNDO"));
        reported[1].Failure.Should().BeNull();
    }

    /// <summary>GIVEN a deterministic deadline, WHEN exceeded during cleanup, THEN subsequent compensations are skipped.</summary>
    [Fact]
    public async Task Deadline_ShouldStopStartingCompensationsAndReportTimeout()
    {
        var clock = new TestTimeProvider();
        var original = new InvalidOperationException("primary");
        var reported = new List<Exception?>();
        var seen = new List<int>();
        var timeout = TimeSpan.FromSeconds(5);
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 1), _ =>
            {
                seen.Add(1);
                return Result.Success();
            })
            .ThenCompensated((s, _) => Task.FromResult(Result<int>.Success(s + 1)),
                (_, token) =>
                {
                    seen.Add(2);
                    clock.Advance(timeout);
                    token.IsCancellationRequested.Should().BeTrue();
                    return Task.FromResult(Result.Success());
                })
            .Then(_ => throw original)
            .CompensateOnExceptionalTermination(timeout, (_, _, failure) => reported.Add(failure), clock)
            .Build();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(async () => { await workflow.ExecuteAsync(0, TestContext.Current.CancellationToken); });
        thrown.Should().BeSameAs(original);
        seen.Should().Equal(2);
        reported.Should().ContainSingle().Which.Should().BeOfType<TimeoutException>();
    }

    /// <summary>GIVEN a throwing cleanup registration WHEN the deadline fires THEN the timer is safe and the primary failure survives.</summary>
    [Fact]
    public async Task Deadline_ThrowingCancellationCallback_ShouldReportAndPreservePrimary()
    {
        var clock = new TestTimeProvider();
        var primary = new InvalidOperationException("primary");
        var callbackFailure = new InvalidOperationException("cleanup callback");
        var reported = new List<(Exception Original, Exception? Failure)>();
        var callbacks = 0;
        var earlierCalls = 0;
        var timeout = TimeSpan.FromSeconds(5);
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 1), _ =>
            {
                earlierCalls++;
                return Result.Success();
            })
            .ThenCompensated((s, _) => Task.FromResult(Result<int>.Success(s + 1)), async (_, token) =>
            {
                using var registration = token.Register(() =>
                {
                    callbacks++;
                    throw callbackFailure;
                });
                started.SetResult(true);
                return await finish.Task;
            })
            .Then(_ => throw primary)
            .CompensateOnExceptionalTermination(timeout, (original, _, failure) => reported.Add((original, failure)), clock)
            .Build();

        var running = workflow.ExecuteAsync(0, TestContext.Current.CancellationToken).AsTask();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var timerFailure = Record.Exception(() => clock.Advance(timeout));
        finish.TrySetResult(Result.Success());

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => running.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        timerFailure.Should().BeNull();
        thrown.Should().BeSameAs(primary);
        callbacks.Should().Be(1);
        earlierCalls.Should().Be(0);
        reported.Should().HaveCount(2);
        reported.Should().OnlyContain(entry => entry.Original == primary);
        reported.Select(entry => entry.Failure).OfType<AggregateException>().Should().ContainSingle()
            .Which.InnerExceptions.Should().Contain(callbackFailure);
        reported.Select(entry => entry.Failure).OfType<TimeoutException>().Should().ContainSingle();
    }

    /// <summary>GIVEN a compensation observer in flight WHEN the timer callback throws THEN observers never overlap.</summary>
    [Fact]
    public async Task Deadline_ThrowingCallback_ShouldNotInvokeObserverConcurrently()
    {
        var clock = new TestTimeProvider();
        var primary = new InvalidOperationException("primary");
        var callbackFailure = new InvalidOperationException("callback");
        var timeout = TimeSpan.FromSeconds(5);
        var observerStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var releaseObserver = new ManualResetEventSlim();
        var observed = new System.Collections.Concurrent.ConcurrentQueue<Exception?>();
        var active = 0;
        var overlaps = 0;
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated((s, _) => Task.FromResult(Result<int>.Success(s + 1)), (_, token) =>
            {
                token.Register(() => throw callbackFailure);
                return Task.FromResult(Result.Failure(Error.Failure("UNDO")));
            })
            .Then(_ => throw primary)
            .CompensateOnExceptionalTermination(timeout, (_, error, failure) =>
            {
                if (Interlocked.Increment(ref active) != 1)
                {
                    Interlocked.Increment(ref overlaps);
                }

                try
                {
                    if (error is not null)
                    {
                        observerStarted.SetResult(true);
                        releaseObserver.Wait(TimeSpan.FromSeconds(5));
                    }

                    observed.Enqueue(failure);
                }
                finally
                {
                    Interlocked.Decrement(ref active);
                }
            }, clock)
            .Build();

        var running = Task.Run(async () => await workflow.ExecuteAsync(0, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);
        try
        {
            await observerStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Record.Exception(() => clock.Advance(timeout)).Should().BeNull();
            // The timer is done, but the observer is still blocked inside the compensation loop.
            overlaps.Should().Be(0);
        }
        finally
        {
            releaseObserver.Set();
        }

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => running.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        thrown.Should().BeSameAs(primary);
        observed.Should().HaveCount(2);
        observed.OfType<AggregateException>().Should().ContainSingle()
            .Which.InnerExceptions.Should().Contain(callbackFailure);
    }

    /// <summary>GIVEN a non-cooperative callback in flight WHEN compensation completes THEN its failure is reported once without delaying the primary.</summary>
    [Fact]
    public async Task Deadline_InFlightThrowingCallback_ShouldNotBlockOriginalTermination()
    {
        var clock = new TestTimeProvider();
        var primary = new InvalidOperationException("primary");
        var callbackFailure = new InvalidOperationException("late callback");
        var timeout = TimeSpan.FromSeconds(5);
        var compensationStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var releaseCallback = new ManualResetEventSlim();
        var observed = new System.Collections.Concurrent.ConcurrentQueue<Exception?>();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated((s, _) => Task.FromResult(Result<int>.Success(s + 1)), (_, token) =>
            {
                token.Register(() =>
                {
                    callbackStarted.SetResult(true);
                    if (!releaseCallback.Wait(TimeSpan.FromSeconds(10)))
                    {
                        throw new TimeoutException("test did not release callback");
                    }

                    throw callbackFailure;
                });
                compensationStarted.SetResult(true);
                return finish.Task;
            })
            .Then(_ => throw primary)
            .CompensateOnExceptionalTermination(timeout, (_, _, failure) => observed.Enqueue(failure), clock)
            .Build();

        var running = workflow.ExecuteAsync(0, TestContext.Current.CancellationToken).AsTask();
        await compensationStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var firing = Task.Run(() => clock.Advance(timeout), TestContext.Current.CancellationToken);
        try
        {
            await callbackStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            finish.TrySetResult(Result.Success());

            var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
                () => running.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            thrown.Should().BeSameAs(primary);
            firing.IsCompleted.Should().BeFalse();
            observed.Should().BeEmpty();
        }
        finally
        {
            releaseCallback.Set();
            finish.TrySetResult(Result.Success());
        }

        await firing.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        observed.Should().ContainSingle().Which.Should().BeOfType<AggregateException>()
            .Which.InnerExceptions.Should().Contain(callbackFailure);
    }

    /// <summary>GIVEN a returned Result failure, WHEN opted in, THEN the existing compensation and recovery contract remains.</summary>
    [Fact]
    public async Task ReturnedFailure_ShouldKeepNormalPathAndCallerToken()
    {
        using var caller = new CancellationTokenSource();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated((s, _) => Task.FromResult(Result<int>.Success(s + 1)),
                (_, token) =>
                {
                    token.Should().Be(caller.Token);
                    return Task.FromResult(Result.Failure(Error.Failure("UNDO")));
                })
            .Then(_ => Result<int>.Failure(Error.Failure("PRIMARY")))
            .CompensateOnExceptionalTermination(TimeSpan.FromMinutes(1), (_, _, _) => throw new InvalidOperationException("not used"))
            .Build();

        var result = await workflow.ExecuteAsync(0, caller.Token);
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("PRIMARY"));
        error.CompensationErrors.Should().Equal(Error.Failure("UNDO"));
    }

    /// <summary>GIVEN no completed compensated step, WHEN throwing, THEN the primary exception propagates immediately.</summary>
    [Fact]
    public async Task NoCompletedStep_ShouldNotRunCleanup()
    {
        var original = new InvalidOperationException("primary");
        var workflow = WorkflowBuilder<int>.Create()
            .Then(_ => throw original)
            .CompensateOnExceptionalTermination(TimeSpan.FromMinutes(1))
            .Build();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(async () => { await workflow.ExecuteAsync(0, TestContext.Current.CancellationToken); });
        thrown.Should().BeSameAs(original);
    }

    /// <summary>GIVEN a snapshot and disabled-by-default workflow, WHEN the builder changes, THEN only the new build opts in.</summary>
    [Fact]
    public async Task BuilderSnapshot_ShouldNotChangeExistingWorkflow()
    {
        var original = new InvalidOperationException("primary");
        var count = 0;
        var builder = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 1), _ =>
            {
                count++;
                return Result.Success();
            })
            .Then(_ => throw original);
        var legacy = builder.Build();
        var optedIn = builder.CompensateOnExceptionalTermination(TimeSpan.FromSeconds(1)).Build();

        await Assert.ThrowsAsync<InvalidOperationException>(async () => { await legacy.ExecuteAsync(0, TestContext.Current.CancellationToken); });
        count.Should().Be(0);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => { await optedIn.ExecuteAsync(0, TestContext.Current.CancellationToken); });
        count.Should().Be(1);
    }

    /// <summary>GIVEN a zero, negative or excessive deadline, WHEN configuring, THEN the builder rejects it.</summary>
    [Fact]
    public void InvalidDeadline_ShouldThrow()
    {
        var builder = WorkflowBuilder<int>.Create();
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.CompensateOnExceptionalTermination(TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.CompensateOnExceptionalTermination(Timeout.InfiniteTimeSpan));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.CompensateOnExceptionalTermination(TimeSpan.MaxValue));
    }
}
