// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Resilience.Tests;

/// <summary>Hedging copies, winner selection, staggered launches and cancellation.</summary>
public class ResilienceHedgingTests
{
    /// <summary>GIVEN two hedged copies WHEN one succeeds THEN the first success wins and the loser is cancelled.</summary>
    [Fact]
    public async Task Hedge_ShouldReturnFirstSuccessAndCancelLosers()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Hedge(maxHedgedAttempts: 2, hedgeDelay: TimeSpan.FromMilliseconds(10))
            .Build();
        var gates = new[]
        {
            new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously),
            new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously),
        };
        var started = new[]
        {
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously),
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously),
        };
        var calls = 0;
        var canceled = new int[1];

        var running = policy.ExecuteAsync<int>(async token =>
        {
            var index = Interlocked.Increment(ref calls) - 1;
            started[index].TrySetResult(true);
            token.Register(() => Interlocked.Increment(ref canceled[0]));
            return await gates[index].Task.WaitAsync(token);
        }, TestContext.Current.CancellationToken).AsTask();

        await Task.WhenAll(started[0].Task, started[1].Task)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        gates[1].SetResult(Result<int>.Success(7));
        var result = await running;

        calls.Should().Be(2);
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(7);
        canceled[0].Should().BeGreaterThanOrEqualTo(1);
    }

    /// <summary>GIVEN every hedged copy fails WHEN all complete THEN the last failure is returned.</summary>
    [Fact]
    public async Task Hedge_WhenAllFail_ShouldReturnLastFailure()
    {
        var provider = new TestTimeProvider();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Hedge(maxHedgedAttempts: 2, hedgeDelay: TimeSpan.FromMilliseconds(50))
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Failure(Error.Timeout("E" + calls)));
        });

        calls.Should().Be(2);
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("E2");
        provider.RecordedDueTimes.Should().BeEmpty();
    }

    /// <summary>GIVEN one hedged copy throws WHEN it fails THEN the exception propagates and peers cancel.</summary>
    [Fact]
    public async Task Hedge_WhenCopyThrows_ShouldCancelPeersAndPropagate()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Hedge(maxHedgedAttempts: 2, hedgeDelay: TimeSpan.FromMilliseconds(10))
            .Build();
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new[]
        {
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously),
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously),
        };
        var calls = 0;

        var running = policy.ExecuteAsync<int>(async token =>
        {
            var index = Interlocked.Increment(ref calls) - 1;
            started[index].TrySetResult(true);
            if (index == 0)
            {
                await release.Task.WaitAsync(token);
                throw new InvalidOperationException("boom");
            }

            await Task.Delay(Timeout.Infinite, token);
            return Result<int>.Success(1);
        }, TestContext.Current.CancellationToken).AsTask();

        await Task.WhenAll(started[0].Task, started[1].Task)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        release.SetResult(true);

        await FluentActions.Awaiting(async () => await running)
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("boom");
    }

    /// <summary>GIVEN a single hedged copy WHEN executed THEN only one call runs with no delay timer.</summary>
    [Fact]
    public async Task Hedge_WithSingleCopy_ShouldNotRunPeers()
    {
        var provider = new TestTimeProvider();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Hedge(maxHedgedAttempts: 1, hedgeDelay: TimeSpan.FromMilliseconds(50))
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(1));
        });

        calls.Should().Be(1);
        result.IsSuccess.Should().BeTrue();
        provider.RecordedDueTimes.Should().BeEmpty();
    }

    /// <summary>GIVEN hedge delay WHEN the first copy is pending THEN copies start staggered by the delay.</summary>
    [Fact]
    public async Task Hedge_ShouldStaggerCopiesByHedgeDelay()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Hedge(maxHedgedAttempts: 3, hedgeDelay: TimeSpan.FromMilliseconds(50))
            .Build();
        var gates = new[]
        {
            new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously),
            new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously),
            new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously),
        };
        var started = new TaskCompletionSource<bool>[3];
        for (var index = 0; index < started.Length; index++)
        {
            started[index] = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        var calls = 0;
        var running = policy.ExecuteAsync<int>(async token =>
        {
            var index = Interlocked.Increment(ref calls) - 1;
            started[index].TrySetResult(true);
            return await gates[index].Task.WaitAsync(token);
        }, TestContext.Current.CancellationToken).AsTask();

        await started[0].Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        calls.Should().Be(1);

        provider.Advance(TimeSpan.FromMilliseconds(50));
        await started[1].Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        calls.Should().Be(2);

        provider.Advance(TimeSpan.FromMilliseconds(50));
        await started[2].Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        calls.Should().Be(3);

        gates[2].SetResult(Result<int>.Success(9));
        var result = await running;

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(9);
        provider.RecordedDueTimes.Should().Equal(
            TimeSpan.FromMilliseconds(50),
            TimeSpan.FromMilliseconds(50));
    }

    /// <summary>GIVEN a typed result WHEN hedged THEN a successful copy flows through the typed overload.</summary>
    [Fact]
    public async Task Hedge_ShouldWorkForTypedResults()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Hedge(maxHedgedAttempts: 2, hedgeDelay: TimeSpan.FromMilliseconds(10))
            .Build();

        var result = await policy.RunAsync<int, string>(
            _ =>
            {
                calls++;
                return Task.FromResult(Result<int, string>.Success(3));
            },
            error => error.Code);

        calls.Should().Be(1);
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(3);
    }

    /// <summary>GIVEN all hedge copies ignore cancellation WHEN the caller cancels THEN the policy stops waiting.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Hedge_CallerCancellationShouldAbandonNonCooperativeCopies(bool typed)
    {
        using var source = new CancellationTokenSource();
        var release = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var tokens = new List<CancellationToken>();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(new TestTimeProvider())
            .Hedge(maxHedgedAttempts: 2, hedgeDelay: TimeSpan.Zero)
            .Build();

        Task running = typed
            ? policy.ExecuteAsync<int, string>(
                async token =>
                {
                    tokens.Add(token);
                    return Result<int, string>.Success(await release.Task);
                },
                error => error.Code,
                cancellationToken: source.Token).AsTask()
            : policy.ExecuteAsync<int>(async token =>
            {
                tokens.Add(token);
                return Result<int>.Success(await release.Task);
            }, source.Token).AsTask();

        try
        {
            tokens.Should().HaveCount(2);
            source.Cancel();

            await FluentActions.Awaiting(() => running.WaitAsync(
                    TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken))
                .Should().ThrowAsync<OperationCanceledException>();
            release.Task.IsCompleted.Should().BeFalse();
            tokens.Should().OnlyContain(token => token.IsCancellationRequested);
        }
        finally
        {
            release.TrySetResult(1);
        }
    }
}
