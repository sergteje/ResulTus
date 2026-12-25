// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Resilience.Tests;

/// <summary>Circuit breaker state machine, half-open probing and concurrency.</summary>
public class ResilienceCircuitBreakerTests
{
    private static Task<Result<int>> Transient() => Task.FromResult(Result<int>.Failure(Error.Timeout("T")));

    private static Task<Result<int>> ValidationFailure() => Task.FromResult(Result<int>.Failure(Error.Validation("V")));

    private static Task<Result<int>> Success(int value) => Task.FromResult(Result<int>.Success(value));

    /// <summary>GIVEN consecutive transient failures WHEN the threshold is reached THEN calls fail fast and recover after a probe.</summary>
    [Fact]
    public async Task Circuit_ShouldOpenFailFastAndCloseAfterProbeSuccess()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .CircuitBreaker(failureThreshold: 2, openDuration: TimeSpan.FromSeconds(30))
            .Build();
        var calls = 0;

        (await policy.RunAsync(_ =>
        {
            calls++;
            return Transient();
        })).IsFailure.Should().BeTrue();
        (await policy.RunAsync(_ =>
        {
            calls++;
            return Transient();
        })).IsFailure.Should().BeTrue();
        calls.Should().Be(2);

        var rejected = await policy.RunAsync(_ =>
        {
            calls++;
            return Success(1);
        });

        calls.Should().Be(2);
        rejected.IsFailure.Should().BeTrue();
        rejected.TryGetError(out var openError).Should().BeTrue();
        openError.Code.Should().Be(ResilienceErrors.CircuitOpenCode);
        openError.Type.Should().Be(ErrorType.Failure);

        provider.Advance(TimeSpan.FromSeconds(30));
        var probe = await policy.RunAsync(_ =>
        {
            calls++;
            return Success(9);
        });
        calls.Should().Be(3);
        probe.IsSuccess.Should().BeTrue();

        var after = await policy.RunAsync(_ =>
        {
            calls++;
            return Success(10);
        });
        calls.Should().Be(4);
        after.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(10);
    }

    /// <summary>GIVEN an open circuit WHEN the half-open probe fails THEN the circuit reopens for another window.</summary>
    [Fact]
    public async Task Circuit_ShouldReopenWhenProbeFails()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .CircuitBreaker(failureThreshold: 1, openDuration: TimeSpan.FromSeconds(10))
            .Build();
        var calls = 0;

        await policy.RunAsync(_ =>
        {
            calls++;
            return Transient();
        });
        calls.Should().Be(1);

        provider.Advance(TimeSpan.FromSeconds(10));
        var probe = await policy.RunAsync(_ =>
        {
            calls++;
            return Transient();
        });
        calls.Should().Be(2);
        probe.IsFailure.Should().BeTrue();

        var rejected = await policy.RunAsync(_ =>
        {
            calls++;
            return Success(1);
        });
        calls.Should().Be(2);
        rejected.IsFailure.Should().BeTrue();

        provider.Advance(TimeSpan.FromSeconds(5));
        rejected = await policy.RunAsync(_ =>
        {
            calls++;
            return Success(1);
        });
        calls.Should().Be(2);

        provider.Advance(TimeSpan.FromSeconds(5));
        var recovered = await policy.RunAsync(_ =>
        {
            calls++;
            return Success(2);
        });
        calls.Should().Be(3);
        recovered.IsSuccess.Should().BeTrue();
    }

    /// <summary>GIVEN a half-open probe in flight WHEN another caller arrives THEN it fails fast until the probe completes.</summary>
    [Fact]
    public async Task Circuit_HalfOpen_ShouldAllowSingleProbe()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .CircuitBreaker(failureThreshold: 1, openDuration: TimeSpan.FromSeconds(10))
            .Build();

        await policy.RunAsync(_ => Transient());
        provider.Advance(TimeSpan.FromSeconds(10));

        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var probeRunning = policy.RunAsync<int>(async _ =>
        {
            started.TrySetResult(true);
            return await release.Task;
        }).AsTask();

        await started.Task;
        var second = await policy.RunAsync(_ => Success(1));
        second.IsFailure.Should().BeTrue();
        second.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be(ResilienceErrors.CircuitOpenCode);

        release.SetResult(Result<int>.Success(5));
        var probe = await probeRunning;
        probe.IsSuccess.Should().BeTrue();

        var next = await policy.RunAsync(_ => Success(6));
        next.IsSuccess.Should().BeTrue();
    }

    /// <summary>GIVEN transient then non-transient failures WHEN counted THEN only transient ones trip the circuit.</summary>
    [Fact]
    public async Task Circuit_ShouldIgnoreNonTransientFailuresAndResetCount()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .CircuitBreaker(failureThreshold: 2, openDuration: TimeSpan.FromSeconds(10))
            .Build();

        (await policy.RunAsync(_ => Transient())).IsFailure.Should().BeTrue();
        (await policy.RunAsync(_ => ValidationFailure())).IsFailure.Should().BeTrue();
        (await policy.RunAsync(_ => Transient())).IsFailure.Should().BeTrue();

        var allowed = await policy.RunAsync(_ => Success(1));
        allowed.IsSuccess.Should().BeTrue();
    }

    /// <summary>GIVEN a call in flight when another call opens the circuit THEN the stale success does not close it.</summary>
    [Fact]
    public async Task Circuit_StaleCompletionShouldNotCloseNewlyOpenedCircuit()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .CircuitBreaker(failureThreshold: 1, openDuration: TimeSpan.FromSeconds(10))
            .Build();

        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstRunning = policy.RunAsync<int>(async _ =>
        {
            started.TrySetResult(true);
            return await release.Task;
        }).AsTask();

        await started.Task;
        var second = await policy.RunAsync(_ => Transient());
        second.IsFailure.Should().BeTrue();

        release.SetResult(Result<int>.Success(1));
        var first = await firstRunning;
        first.IsSuccess.Should().BeTrue();

        var third = await policy.RunAsync(_ => Success(2));
        third.IsFailure.Should().BeTrue();
        third.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be(ResilienceErrors.CircuitOpenCode);
    }

    /// <summary>GIVEN caller cancellation during a probe WHEN the next call arrives THEN it can probe again.</summary>
    [Fact]
    public async Task Circuit_CancellationDuringProbeShouldReleaseSlot()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .CircuitBreaker(failureThreshold: 1, openDuration: TimeSpan.FromSeconds(10))
            .Build();

        await policy.RunAsync(_ => Transient());
        provider.Advance(TimeSpan.FromSeconds(10));

        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var source = new CancellationTokenSource();
        var probe = policy.ExecuteAsync<int>(async ct =>
        {
            started.TrySetResult(true);
            await Task.Delay(Timeout.Infinite, ct);
            return Result<int>.Success(1);
        }, source.Token).AsTask();

        await started.Task;
        source.Cancel();
        await FluentActions.Awaiting(async () => await probe)
            .Should().ThrowAsync<OperationCanceledException>();

        var next = await policy.RunAsync(_ => Success(7));
        next.IsSuccess.Should().BeTrue();
        next.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(7);
    }

    /// <summary>GIVEN an exception during a probe WHEN it propagates THEN the slot is released for the next caller.</summary>
    [Fact]
    public async Task Circuit_ExceptionDuringProbeShouldReleaseSlotAndPropagate()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .CircuitBreaker(failureThreshold: 1, openDuration: TimeSpan.FromSeconds(10))
            .Build();

        await policy.RunAsync(_ => Transient());
        provider.Advance(TimeSpan.FromSeconds(10));

        await FluentActions.Awaiting(async () => await policy.RunAsync<int>(
                _ => throw new InvalidOperationException("boom")))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("boom");

        var next = await policy.RunAsync(_ => Success(3));
        next.IsSuccess.Should().BeTrue();
    }

    /// <summary>GIVEN a half-open probe WHEN its transient classifier throws THEN the next call may probe again.</summary>
    [Fact]
    public async Task Circuit_ClassifierExceptionDuringProbeShouldReleaseSlot()
    {
        var provider = new TestTimeProvider();
        var classifierException = new InvalidOperationException("classifier");
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .WithTransientClassifier(error => error.Code == "THROW" ? throw classifierException : true)
            .CircuitBreaker(failureThreshold: 1, openDuration: TimeSpan.FromSeconds(10))
            .Build();

        (await policy.RunAsync(_ => Transient())).IsFailure.Should().BeTrue();
        provider.Advance(TimeSpan.FromSeconds(10));

        var thrown = await FluentActions.Awaiting(async () => await policy.RunAsync(
            _ => Task.FromResult(Result<int>.Failure(Error.Timeout("THROW")))))
            .Should().ThrowAsync<InvalidOperationException>();
        thrown.Which.Should().BeSameAs(classifierException);

        var recovered = await policy.RunAsync(_ => Success(8));
        recovered.IsSuccess.Should().BeTrue();
        (await policy.RunAsync(_ => Success(9))).IsSuccess.Should().BeTrue();
    }


    /// <summary>GIVEN UTC jumps without elapsed time WHEN the circuit is open THEN only elapsed time admits the probe.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public async Task Circuit_ShouldIgnoreUtcCorrections(int hours)
    {
        var clock = new TestTimeProvider();
        var window = TimeSpan.FromSeconds(10);
        var policy = new ResiliencePolicyBuilder().WithTimeProvider(clock).CircuitBreaker(1, window).Build();

        (await policy.RunAsync(_ => Transient())).IsFailure.Should().BeTrue();
        clock.AdjustUtc(TimeSpan.FromHours(hours));
        (await policy.RunAsync(_ => Success(1))).IsFailure.Should().BeTrue();
        clock.Advance(window);
        (await policy.RunAsync(_ => Success(2))).IsSuccess.Should().BeTrue();
    }
}
