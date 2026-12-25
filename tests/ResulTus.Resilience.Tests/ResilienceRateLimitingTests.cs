// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Resilience.Tests;

/// <summary>Fixed-window rate limiting, queueing, cancellation and rejection.</summary>
public class ResilienceRateLimitingTests
{
    /// <summary>GIVEN a permit limit WHEN exhausted with no queue THEN the next call fails fast.</summary>
    [Fact]
    public async Task RateLimit_ShouldRejectWhenQueueIsEmpty()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .RateLimit(permitLimit: 1, window: TimeSpan.FromSeconds(10))
            .Build();
        var calls = 0;

        (await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(1));
        })).IsSuccess.Should().BeTrue();

        var rejected = await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(2));
        });

        calls.Should().Be(1);
        rejected.IsFailure.Should().BeTrue();
        rejected.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be(ResilienceErrors.RateLimitedCode);
        error.Type.Should().Be(ErrorType.Failure);
    }

    /// <summary>GIVEN a permit limit WHEN the window elapses THEN permits are available again.</summary>
    [Fact]
    public async Task RateLimit_ShouldAllowPermitsInNextWindow()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .RateLimit(permitLimit: 2, window: TimeSpan.FromSeconds(10))
            .Build();
        var calls = 0;

        ValueTask<Result<int>> Run() => policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(calls));
        });

        (await Run()).IsSuccess.Should().BeTrue();
        (await Run()).IsSuccess.Should().BeTrue();
        (await Run()).IsFailure.Should().BeTrue();
        calls.Should().Be(2);

        provider.Advance(TimeSpan.FromSeconds(10));
        (await Run()).IsSuccess.Should().BeTrue();
        calls.Should().Be(3);
    }

    /// <summary>GIVEN a queue slot WHEN the window is exhausted THEN the caller waits for the next window.</summary>
    [Fact]
    public async Task RateLimit_QueuedCaller_ShouldWaitForNextWindow()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .RateLimit(permitLimit: 1, window: TimeSpan.FromSeconds(10), queueLimit: 1)
            .Build();
        var calls = 0;

        (await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(1));
        })).IsSuccess.Should().BeTrue();

        var queued = policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(2));
        }).AsTask();

        await provider.TimerCreated.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        queued.IsCompleted.Should().BeFalse();
        calls.Should().Be(1);

        provider.Advance(TimeSpan.FromSeconds(10));
        var result = await queued;

        calls.Should().Be(2);
        result.IsSuccess.Should().BeTrue();
    }

    /// <summary>GIVEN a full queue WHEN another caller arrives THEN it fails fast without invoking the operation.</summary>
    [Fact]
    public async Task RateLimit_FullQueue_ShouldFailFastForExtraCaller()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .RateLimit(permitLimit: 1, window: TimeSpan.FromSeconds(10), queueLimit: 1)
            .Build();
        var calls = 0;

        (await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(1));
        })).IsSuccess.Should().BeTrue();

        var queued = policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(2));
        }).AsTask();
        await provider.TimerCreated.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var rejected = await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(3));
        });
        rejected.IsFailure.Should().BeTrue();
        rejected.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be(ResilienceErrors.RateLimitedCode);
        calls.Should().Be(1);

        provider.Advance(TimeSpan.FromSeconds(10));
        (await queued).IsSuccess.Should().BeTrue();
        calls.Should().Be(2);
    }

    /// <summary>GIVEN a queued caller WHEN it cancels THEN the cancellation propagates and the slot is released.</summary>
    [Fact]
    public async Task RateLimit_CancellationWhileQueued_ShouldReleaseSlot()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .RateLimit(permitLimit: 1, window: TimeSpan.FromSeconds(10), queueLimit: 1)
            .Build();
        var calls = 0;

        (await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(1));
        })).IsSuccess.Should().BeTrue();

        using var source = new CancellationTokenSource();
        var canceled = policy.ExecuteAsync(async token =>
        {
            calls++;
            await Task.Yield();
            return Result<int>.Success(2);
        }, source.Token).AsTask();

        await provider.TimerCreated.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        source.Cancel();

        await FluentActions.Awaiting(async () => await canceled)
            .Should().ThrowAsync<OperationCanceledException>();
        calls.Should().Be(1);

        var replacement = policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(3));
        }).AsTask();
        provider.Advance(TimeSpan.FromSeconds(10));

        (await replacement).IsSuccess.Should().BeTrue();
        calls.Should().Be(2);
    }

    /// <summary>GIVEN a rate-limited rejection WHEN typed THEN it maps through the policy error factory.</summary>
    [Fact]
    public async Task RateLimit_TypedRejection_ShouldMapThroughFactory()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .RateLimit(permitLimit: 1, window: TimeSpan.FromSeconds(10))
            .Build();

        var first = await policy.RunAsync<int, string>(
            _ => Task.FromResult(Result<int, string>.Success(1)),
            error => error.Code);
        first.IsSuccess.Should().BeTrue();

        var rejected = await policy.RunAsync<int, string>(
            _ => Task.FromResult(Result<int, string>.Success(2)),
            error => error.Code);

        rejected.IsFailure.Should().BeTrue();
        rejected.TryGetError(out var error).Should().BeTrue();
        error.Should().Be(ResilienceErrors.RateLimitedCode);
    }

    /// <summary>GIVEN a circuit breaker and rate limiter WHEN the queue rejects THEN the breaker is untouched.</summary>
    [Fact]
    public async Task RateLimit_RejectionShouldNotOpenTheCircuitBreaker()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .RateLimit(permitLimit: 1, window: TimeSpan.FromSeconds(10))
            .CircuitBreaker(failureThreshold: 1, openDuration: TimeSpan.FromSeconds(30))
            .Build();
        var calls = 0;

        (await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(1));
        })).IsSuccess.Should().BeTrue();

        (await policy.RunAsync(_ => Task.FromResult(Result<int>.Success(2)))).IsFailure.Should().BeTrue();

        provider.Advance(TimeSpan.FromSeconds(10));
        var allowed = await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(3));
        });

        calls.Should().Be(2);
        allowed.IsSuccess.Should().BeTrue();
    }

    /// <summary>Waking just the oldest waiter must make progress even with another caller queued.</summary>
    [Fact]
    public async Task RateLimit_FirstWake_ShouldGrantOldestPermit()
    {
        var clock = new TestTimeProvider();
        var window = TimeSpan.FromSeconds(10);
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).RateLimit(1, window, 2).Build();
        Task<Result<int>> Run() => policy.RunAsync(_ => Task.FromResult(Result<int>.Success(1))).AsTask();

        (await Run()).IsSuccess.Should().BeTrue();
        var first = Run();
        var second = Run();
        first.IsCompleted.Should().BeFalse();
        second.IsCompleted.Should().BeFalse();

        clock.Advance(window, firstOnly: true);
        (await Guard(first)).IsSuccess.Should().BeTrue();
        second.IsCompleted.Should().BeFalse();
        await Guard(clock.TimerCreated.Task);
        clock.Advance(window);
        (await Guard(second)).IsSuccess.Should().BeTrue();
    }

    /// <summary>Each window admits exactly the next batch, even under sustained queue pressure.</summary>
    [Theory]
    [InlineData(2, 1)]
    [InlineData(2, 3)]
    [InlineData(5, 1)]
    [InlineData(5, 3)]
    [InlineData(100, 1)]
    [InlineData(100, 3)]
    public async Task RateLimit_ShouldDrainInBoundedBatches(int count, int permits)
    {
        var clock = new TestTimeProvider();
        var window = TimeSpan.FromSeconds(10);
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).RateLimit(permits, window, count).Build();
        Task<Result<int>> Run() => policy.RunAsync(_ => Task.FromResult(Result<int>.Success(1))).AsTask();

        for (var i = 0; i < permits; i++)
        {
            (await Run()).IsSuccess.Should().BeTrue();
        }

        var pending = Enumerable.Range(0, count).Select(_ => Run()).ToArray();
        (await Guard(Run())).IsFailure.Should().BeTrue();
        for (var i = 0; i < count; i += permits)
        {
            await Guard(clock.TimerCreated.Task);
            pending.Skip(i).Should().OnlyContain(task => !task.IsCompleted);
            clock.Advance(window);
            foreach (var task in pending.Skip(i).Take(permits))
            {
                (await Guard(task)).IsSuccess.Should().BeTrue();
            }
        }
    }

    /// <summary>Cancelling the head and a middle caller frees exactly two slots behind the survivor.</summary>
    [Fact]
    public async Task RateLimit_Cancellation_ShouldPreserveSurvivorOrder()
    {
        var clock = new TestTimeProvider();
        var window = TimeSpan.FromSeconds(10);
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).RateLimit(1, window, 3).Build();
        Task<Result<int>> Run(CancellationToken token) =>
            policy.ExecuteAsync<int>(_ => Task.FromResult(Result<int>.Success(1)), token).AsTask();
        Task<Result<int, string>> Typed() => policy.RunAsync<int, string>(
            _ => Task.FromResult(Result<int, string>.Success(1)), error => error.Code).AsTask();

        using var head = new CancellationTokenSource();
        using var middle = new CancellationTokenSource();
        (await Typed()).IsSuccess.Should().BeTrue();
        var first = Run(head.Token);
        var second = Run(middle.Token);
        var survivor = Typed();
        middle.Cancel();
        await FluentActions.Awaiting(async () => await Guard(second)).Should().ThrowAsync<OperationCanceledException>();
        clock.Advance(TimeSpan.Zero);
        head.Cancel();
        await FluentActions.Awaiting(async () => await Guard(first)).Should().ThrowAsync<OperationCanceledException>();

        var replacement = Typed();
        var last = Typed();
        (await Guard(Typed())).IsFailure.Should().BeTrue();
        foreach (var task in new[] { survivor, replacement, last })
        {
            await Guard(clock.TimerCreated.Task);
            task.IsCompleted.Should().BeFalse();
            clock.Advance(window);
            (await Guard(task)).IsSuccess.Should().BeTrue();
        }
    }

    /// <summary>A cancellation after the clock rolls over but before the timer fires preserves capacity.</summary>
    [Fact]
    public async Task RateLimit_CancelAtBoundary_ShouldAdmitSuccessorInSameWindow()
    {
        var clock = new TestTimeProvider();
        var window = TimeSpan.FromSeconds(10);
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).RateLimit(1, window, 2).Build();
        using var source = new CancellationTokenSource();
        Task<Result<int>> Run() => policy.RunAsync(_ => Task.FromResult(Result<int>.Success(1))).AsTask();

        (await Run()).IsSuccess.Should().BeTrue();
        var head = policy.ExecuteAsync<int>(_ => Task.FromResult(Result<int>.Success(1)), source.Token).AsTask();
        var next = Run();
        clock.Advance(window, beforeFire: source.Cancel);
        await FluentActions.Awaiting(async () => await Guard(head)).Should().ThrowAsync<OperationCanceledException>();
        (await Guard(next)).IsSuccess.Should().BeTrue();
    }

    /// <summary>GIVEN UTC jumps without elapsed time WHEN the window is exhausted THEN only elapsed time refreshes permits.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public async Task RateLimit_ShouldIgnoreUtcCorrections(int hours)
    {
        var clock = new TestTimeProvider();
        var window = TimeSpan.FromSeconds(10);
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).RateLimit(1, window).Build();
        ValueTask<Result<int>> Run() => policy.RunAsync(_ => Task.FromResult(Result<int>.Success(1)));

        (await Run()).IsSuccess.Should().BeTrue();
        clock.AdjustUtc(TimeSpan.FromHours(hours));
        (await Run()).IsFailure.Should().BeTrue();
        clock.Advance(window);
        (await Run()).IsSuccess.Should().BeTrue();
    }

    private static Task<T> Guard<T>(Task<T> task) =>
        task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
}
