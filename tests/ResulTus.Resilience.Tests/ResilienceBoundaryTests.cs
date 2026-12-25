// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience.Tests;

/// <summary>Regression coverage for cancellation cleanup, timer bounds and circuit result commitment.</summary>
public class ResilienceBoundaryTests
{
    private static readonly TimeSpan _maximumTimerDelay = TimeSpan.FromMilliseconds(4_294_967_294);
    private static readonly TimeSpan _testWait = TimeSpan.FromSeconds(5);

    /// <summary>GIVEN throwing cancellation registrations WHEN a hedge completes THEN cleanup cannot replace its outcome.</summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public async Task Hedge_CallbackFailureShouldPreservePrimaryOutcome(bool typed, bool timed, bool primaryFault)
    {
        var provider = new TestTimeProvider();
        var builder = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Hedge(2, TimeSpan.Zero);
        if (timed)
        {
            builder.Timeout(TimeSpan.FromSeconds(10));
        }

        var policy = builder.Build();
        var winner = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loser = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loserStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var primary = new InvalidOperationException("primary operation fault");
        var calls = 0;
        var callbacks = 0;

        Task<int> Copy(CancellationToken token)
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                return winner.Task;
            }

            token.Register(() => Interlocked.Increment(ref callbacks));
            token.Register(() => throw new InvalidOperationException("secondary callback fault"));
            loserStarted.TrySetResult(true);
            return loser.Task;
        }

        Task running = typed
            ? policy.RunAsync<int, string>(
                async token => Result<int, string>.Success(await Copy(token)),
                error => error.Code).AsTask()
            : policy.RunAsync<int>(async token => Result<int>.Success(await Copy(token))).AsTask();

        try
        {
            await loserStarted.Task.WaitAsync(_testWait, TestContext.Current.CancellationToken);

            if (primaryFault)
            {
                winner.SetException(primary);
                var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => running.WaitAsync(_testWait, TestContext.Current.CancellationToken));
                thrown.Should().BeSameAs(primary);
            }
            else
            {
                winner.SetResult(7);
                await running.WaitAsync(_testWait, TestContext.Current.CancellationToken);
                if (typed)
                {
                    (await (Task<Result<int, string>>)running).TryGetValue(out var value).Should().BeTrue();
                    value.Should().Be(7);
                }
                else
                {
                    (await (Task<Result<int>>)running).GetValueOrDefault().Should().Be(7);
                }
            }

            callbacks.Should().Be(1);
            calls.Should().Be(2);
            loser.Task.IsCompleted.Should().BeFalse();
            loser.SetException(new InvalidOperationException("late operation fault"));
            running.IsCompleted.Should().BeTrue();
        }
        finally
        {
            winner.TrySetResult(1);
            loser.TrySetResult(1);
        }
    }

    /// <summary>GIVEN throwing callbacks on caller cancellation THEN the caller's Cancel throws but the policy still cancels.</summary>
    [Fact]
    public async Task Hedge_CallerCancellationCallbackFailureDoesNotReplaceCancellation()
    {
        using var source = new CancellationTokenSource();
        var callerFault = new InvalidOperationException("direct caller registration");
        using var callerRegistration = source.Token.Register(() => throw callerFault);
        var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new ResiliencePolicyBuilder().Hedge(2, TimeSpan.Zero).Build();

        var running = policy.ExecuteAsync<int>(async token =>
        {
            token.Register(() => throw new InvalidOperationException("caller callback"));
            return Result<int>.Success(await pending.Task);
        }, source.Token).AsTask();

        try
        {
            var thrown = Assert.Throws<AggregateException>(() => source.Cancel());
            thrown.Flatten().InnerExceptions.Should().Contain(callerFault);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => running.WaitAsync(_testWait, TestContext.Current.CancellationToken));
        }
        finally
        {
            pending.TrySetResult(1);
        }
    }

    /// <summary>GIVEN timer-backed policy options WHEN configured THEN the platform timer limit is checked eagerly.</summary>
    [Fact]
    public void TimerBounds_ShouldRejectUnsupportedDurationsAndPreserveValidBoundaries()
    {
        var tooLong = _maximumTimerDelay + TimeSpan.FromMilliseconds(1);

        Assert.Equal("baseDelay", Assert.Throws<ArgumentOutOfRangeException>(
            () => new ResiliencePolicyBuilder().Retry(2, tooLong)).ParamName);
        Assert.Equal("maxDelay", Assert.Throws<ArgumentOutOfRangeException>(
            () => new ResiliencePolicyBuilder().Retry(2, TimeSpan.Zero, maxDelay: tooLong)).ParamName);
        Assert.Equal("timeout", Assert.Throws<ArgumentOutOfRangeException>(
            () => new ResiliencePolicyBuilder().Timeout(TimeSpan.MaxValue)).ParamName);
        Assert.Equal("hedgeDelay", Assert.Throws<ArgumentOutOfRangeException>(
            () => new ResiliencePolicyBuilder().Hedge(2, tooLong)).ParamName);
        Assert.Equal("window", Assert.Throws<ArgumentOutOfRangeException>(
            () => new ResiliencePolicyBuilder().RateLimit(1, tooLong, queueLimit: 1)).ParamName);

        var builder = new ResiliencePolicyBuilder();
        builder.Retry(2, TimeSpan.Zero).Hedge(2, TimeSpan.Zero).Timeout(TimeSpan.FromTicks(1));
        builder.Retry(2, _maximumTimerDelay, maxDelay: _maximumTimerDelay)
            .Timeout(_maximumTimerDelay)
            .Hedge(2, _maximumTimerDelay)
            .RateLimit(1, _maximumTimerDelay, queueLimit: 1)
            .Build().Should().NotBeNull();

        Assert.Equal("timeout", Assert.Throws<ArgumentOutOfRangeException>(
            () => new ResiliencePolicyBuilder().Configure(new ResilienceOptions { Timeout = tooLong })).ParamName);
        Assert.Equal("window", Assert.Throws<ArgumentOutOfRangeException>(
            () => new ResiliencePolicyBuilder().Configure(new ResilienceOptions
            {
                RateLimitPermitLimit = 1,
                RateLimitWindow = tooLong,
                RateLimitQueueLimit = 1,
            })).ParamName);
    }

    /// <summary>GIVEN a huge backoff multiplier THEN the computed delay is bounded by the validated maximum.</summary>
    [Fact]
    public async Task Retry_BackoffShouldSaturateAtMaximum()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(3, TimeSpan.FromMilliseconds(1), double.MaxValue, _maximumTimerDelay)
            .Build();
        var calls = 0;

        var result = await policy.RunAsync(_ => Task.FromResult(++calls == 3
            ? Result<int>.Success(1)
            : Result<int>.Failure(Error.Timeout("transient"))));

        result.IsSuccess.Should().BeTrue();
        provider.RecordedDueTimes.Should().Equal(TimeSpan.FromMilliseconds(1), _maximumTimerDelay);
    }

    /// <summary>GIVEN a clock near its maximum THEN pure elapsed window checks need not construct an invalid deadline.</summary>
    [Fact]
    public async Task CircuitAndFailFastRateLimit_ShouldNotOverflowDateArithmetic()
    {
        var provider = new TestTimeProvider();
        provider.Advance(DateTimeOffset.MaxValue - provider.GetUtcNow() - TimeSpan.FromTicks(1));

        var circuit = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .CircuitBreaker(1, TimeSpan.MaxValue)
            .Build();
        var failure = await circuit.RunAsync(_ => Task.FromResult(Result<int>.Failure(Error.Timeout("transient"))));
        failure.IsFailure.Should().BeTrue();
        var rejected = await circuit.RunAsync(_ => Task.FromResult(Result<int>.Success(1)));
        rejected.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be(ResilienceErrors.CircuitOpenCode);

        var limiter = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .RateLimit(1, TimeSpan.MaxValue)
            .Build();
        (await limiter.RunAsync(_ => Task.FromResult(Result<int>.Success(1)))).IsSuccess.Should().BeTrue();
        var limited = await limiter.RunAsync(_ => Task.FromResult(Result<int>.Success(2)));
        limited.TryGetError(out var rateError).Should().BeTrue();
        rateError.Code.Should().Be(ResilienceErrors.RateLimitedCode);
    }

    /// <summary>GIVEN a canceled non-cooperative half-open probe THEN no classifier, retry or outcome commits and one fresh probe is admitted.</summary>
    [Theory]
    [InlineData(false, 0, "success")]
    [InlineData(false, 0, "transient")]
    [InlineData(false, 0, "permanent")]
    [InlineData(true, 0, "success")]
    [InlineData(true, 0, "transient")]
    [InlineData(true, 0, "permanent")]
    [InlineData(false, 1, "success")]
    [InlineData(true, 1, "transient")]
    [InlineData(false, 2, "permanent")]
    [InlineData(true, 2, "success")]
    public async Task CanceledProbe_ShouldNotCommitResult(bool typed, int mode, string lateOutcome)
    {
        using var source = new CancellationTokenSource();
        var provider = new TestTimeProvider();
        var classifications = 0;
        var retries = 0;
        var builder = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .CircuitBreaker(1, TimeSpan.FromSeconds(10))
            .Retry(2, TimeSpan.Zero)
            .WithTransientClassifier(error =>
            {
                classifications++;
                return error.Type == ErrorType.Timeout;
            })
            .OnRetry(_ => retries++);
        if (mode == 1)
        {
            builder.Timeout(TimeSpan.FromSeconds(5));
        }
        else if (mode == 2)
        {
            builder.Hedge(2, TimeSpan.FromSeconds(1));
        }

        var policy = builder.Build();

        async Task<bool> Execute(Func<CancellationToken, Task<string>> operation, CancellationToken token)
        {
            if (typed)
            {
                var result = await policy.ExecuteAsync<int, string>(async ct =>
                {
                    var outcome = await operation(ct);
                    return outcome == "success"
                        ? Result<int, string>.Success(1)
                        : Result<int, string>.Failure(outcome);
                }, error => error.Code, error =>
                {
                    classifications++;
                    return error == "transient";
                }, token);
                return result.IsSuccess;
            }

            var untyped = await policy.ExecuteAsync<int>(async ct =>
            {
                var outcome = await operation(ct);
                return outcome == "success" ? Result<int>.Success(1)
                    : Result<int>.Failure(outcome == "transient" ? Error.Timeout(outcome) : Error.Failure(outcome));
            }, token);
            return untyped.IsSuccess;
        }

        var testToken = TestContext.Current.CancellationToken;
        (await Execute(_ => Task.FromResult("transient"), testToken)).Should().BeFalse();
        classifications = 0;
        retries = 0;
        provider.Advance(TimeSpan.FromSeconds(10));

        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = Execute(_ =>
        {
            started.TrySetResult(true);
            return release.Task;
        }, source.Token);

        try
        {
            await started.Task.WaitAsync(_testWait, testToken);
            source.Cancel();
            release.TrySetResult(lateOutcome);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => canceled.WaitAsync(_testWait, testToken));
            classifications.Should().Be(0);
            retries.Should().Be(0);

            // Cancellation releases the probe, not the half-open state. One fresh probe may enter.
            var fresh = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var freshStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var running = Execute(_ =>
            {
                freshStarted.TrySetResult(true);
                return fresh.Task;
            }, testToken);
            try
            {
                await freshStarted.Task.WaitAsync(_testWait, testToken);
                (await Execute(_ => throw new InvalidOperationException("second probe entered"), testToken))
                    .Should().BeFalse();
            }
            finally
            {
                fresh.TrySetResult("success");
            }

            (await running.WaitAsync(_testWait, testToken)).Should().BeTrue();
            (await Execute(_ => Task.FromResult("success"), testToken)).Should().BeTrue();
        }
        finally
        {
            release.TrySetResult(lateOutcome);
        }
    }

    /// <summary>GIVEN a positive sub-millisecond window THEN a queued caller waits without spinning.</summary>
    [Fact]
    public async Task RateLimit_SubMillisecondWindowShouldSchedulePositiveDelay()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .RateLimit(1, TimeSpan.FromTicks(1), queueLimit: 1)
            .Build();

        (await policy.RunAsync(_ => Task.FromResult(Result<int>.Success(1)))).IsSuccess.Should().BeTrue();
        // Keep this test bounded even if a broken timer loop spins before returning its ValueTask.
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var queued = Task.Run(async () =>
        {
            started.TrySetResult(true);
            return await policy.ExecuteAsync<int>(_ => Task.FromResult(Result<int>.Success(2)), source.Token);
        }, TestContext.Current.CancellationToken);

        try
        {
            await started.Task.WaitAsync(_testWait, TestContext.Current.CancellationToken);
            await provider.TimerCreated.Task.WaitAsync(_testWait, TestContext.Current.CancellationToken);
            provider.RecordedDueTimes.Should().Equal(TimeSpan.FromMilliseconds(1));
            provider.Advance(TimeSpan.FromMilliseconds(1));
            (await queued.WaitAsync(_testWait, TestContext.Current.CancellationToken)).IsSuccess.Should().BeTrue();
        }
        finally
        {
            source.Cancel();
            // The test owns the queued invocation, including the cancellation cleanup.
            try
            {
                await queued.WaitAsync(_testWait, TestContext.Current.CancellationToken);
            }
            catch (OperationCanceledException) when (source.IsCancellationRequested)
            {
            }
        }
    }

    /// <summary>GIVEN cancellation before entry THEN the operation is not called; cancellation after classification begins does not undo a result.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancellation_CommitBoundaryShouldBeExplicit(bool typed)
    {
        using var source = new CancellationTokenSource();
        using var preCanceled = new CancellationTokenSource();
        preCanceled.Cancel();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(new TestTimeProvider())
            .CircuitBreaker(1, TimeSpan.FromSeconds(10))
            .WithTransientClassifier(_ =>
            {
                source.Cancel(); // Classification begins only after the commit boundary.
                return true;
            })
            .Build();

        if (typed)
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => policy.ExecuteAsync<int, string>(
                _ => throw new InvalidOperationException("pre-canceled operation ran"),
                error => error.Code, cancellationToken: preCanceled.Token).AsTask());

            var result = await policy.ExecuteAsync<int, string>(
                _ => Task.FromResult(Result<int, string>.Failure("transient")),
                error => error.Code, _ =>
                {
                    source.Cancel();
                    return true;
                }, source.Token);
            result.IsFailure.Should().BeTrue();
        }
        else
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => policy.ExecuteAsync<int>(
                _ => throw new InvalidOperationException("pre-canceled operation ran"), preCanceled.Token).AsTask());

            var result = await policy.ExecuteAsync<int>(_ => Task.FromResult(Result<int>.Failure(Error.Timeout("transient"))), source.Token);
            result.IsFailure.Should().BeTrue();
        }

        source.IsCancellationRequested.Should().BeTrue();
        var rejected = await policy.RunAsync<int>(_ => throw new InvalidOperationException("open circuit invoked operation"));
        rejected.TryGetError(out var rejectedError).Should().BeTrue();
        rejectedError.Code.Should().Be(ResilienceErrors.CircuitOpenCode);
    }

    /// <summary>Expiry wins over a late synchronous result and survives throwing callbacks.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Timeout_ShouldPreserveDeadline(bool typed, bool synchronous)
    {
        var clock = new TestTimeProvider();
        var timeout = TimeSpan.FromSeconds(1);
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).Timeout(timeout).Build();
        var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbacks = 0;

        Task<int> Run(CancellationToken token)
        {
            token.Register(() =>
            {
                callbacks++;
                throw new InvalidOperationException("secondary callback");
            });
            if (synchronous)
            {
                clock.Advance(timeout);
                return Task.FromResult(42);
            }

            return pending.Task;
        }

        async Task<string> Execute()
        {
            if (typed)
            {
                var response = await policy.RunAsync<int, string>(
                    async token => Result<int, string>.Success(await Run(token)), error => error.Code);
                response.TryGetError(out var code).Should().BeTrue();
                return code!;
            }

            var result = await policy.RunAsync<int>(async token => Result<int>.Success(await Run(token)));
            result.TryGetError(out var error).Should().BeTrue();
            return error.Code;
        }

        var running = Execute();
        if (!synchronous)
        {
            clock.Advance(timeout);
        }

        (await running.WaitAsync(_testWait, TestContext.Current.CancellationToken)).Should().Be(ResilienceErrors.Timeout().Code);
        callbacks.Should().Be(1);
        pending.TrySetResult(42);
        (await policy.RunAsync(_ => Task.FromResult(Result<int>.Success(1)))).IsSuccess.Should().BeTrue();
    }

    /// <summary>Even a large limit needs only one slot on an immediate success.</summary>
    [Fact]
    public async Task Hedge_ShouldAllocateForActualCopies()
    {
        var policy = new ResiliencePolicyBuilder().Hedge(int.MaxValue, TimeSpan.Zero).Build();
        var calls = 0;
        var result = await policy.RunAsync(_ => Task.FromResult(Result<int>.Success(++calls)));
        result.IsSuccess.Should().BeTrue();
        calls.Should().Be(1);
    }
}
