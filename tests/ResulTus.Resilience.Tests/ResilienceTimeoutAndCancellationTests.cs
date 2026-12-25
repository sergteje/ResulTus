// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Resilience.Tests;

/// <summary>Per-attempt timeout, caller cancellation and exception propagation.</summary>
public class ResilienceTimeoutAndCancellationTests
{
    /// <summary>GIVEN a hanging operation WHEN the attempt timeout elapses THEN Timeout failure is returned.</summary>
    [Fact]
    public async Task Timeout_ShouldReturnTimeoutErrorWhenTimerFires()
    {
        var provider = new TestTimeProvider();
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Timeout(TimeSpan.FromSeconds(5))
            .Build();

        var running = policy.RunAsync(async ct =>
        {
            started.TrySetResult(true);
            await Task.Delay(Timeout.Infinite, ct);
            return Result<int>.Success(1);
        }).AsTask();

        await started.Task;
        provider.Advance(TimeSpan.FromSeconds(5));
        var result = await running;

        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be(ResilienceErrors.TimeoutCode);
        error.Type.Should().Be(ErrorType.Timeout);
        provider.RecordedDueTimes.Should().Equal(TimeSpan.FromSeconds(5));
    }

    /// <summary>GIVEN an operation ignoring the token WHEN the timeout elapses THEN waiting is abandoned.</summary>
    [Fact]
    public async Task Timeout_ShouldEnforceEvenWhenOperationIgnoresTheToken()
    {
        var provider = new TestTimeProvider();
        var never = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Timeout(TimeSpan.FromSeconds(5))
            .Build();

        var running = policy.RunAsync(_ => never.Task).AsTask();
        provider.Advance(TimeSpan.FromSeconds(5));
        var result = await running;

        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be(ResilienceErrors.TimeoutCode);
    }

    /// <summary>GIVEN a timeout and retry WHEN the first attempt times out THEN the retry gets a fresh token and succeeds.</summary>
    [Fact]
    public async Task Timeout_ShouldGiveEachRetryAFreshTimeout()
    {
        var provider = new TestTimeProvider();
        var calls = 0;
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero)
            .Timeout(TimeSpan.FromSeconds(5))
            .Build();

        var running = policy.RunAsync(async ct =>
        {
            calls++;
            if (calls == 1)
            {
                started.TrySetResult(true);
                await Task.Delay(Timeout.Infinite, ct);
            }

            return Result<int>.Success(42);
        }).AsTask();

        await started.Task;
        provider.Advance(TimeSpan.FromSeconds(5));
        var result = await running;

        calls.Should().Be(2);
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(42);
        provider.RecordedDueTimes.Should().HaveCount(2);
        provider.RecordedDueTimes.Should().AllBeEquivalentTo(TimeSpan.FromSeconds(5));
    }

    /// <summary>GIVEN every attempt times out WHEN retries are exhausted THEN Timeout failure is returned.</summary>
    [Fact]
    public async Task Timeout_ShouldExhaustRetriesAndReturnTimeoutError()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero)
            .Timeout(TimeSpan.FromSeconds(1))
            .Build();

        var result = await policy.RunAsync(async ct =>
        {
            calls++;
            await Task.Delay(Timeout.Infinite, ct);
            return Result<int>.Success(1);
        });

        calls.Should().Be(2);
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be(ResilienceErrors.TimeoutCode);
    }

    /// <summary>GIVEN a unit result operation WHEN it times out THEN Timeout failure is returned.</summary>
    [Fact]
    public async Task Timeout_ShouldApplyToUnitResult()
    {
        var provider = new TestTimeProvider();
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Timeout(TimeSpan.FromSeconds(5))
            .Build();

        var running = policy.RunAsync(async ct =>
        {
            started.TrySetResult(true);
            await Task.Delay(Timeout.Infinite, ct);
            return Result.Success();
        }).AsTask();

        await started.Task;
        provider.Advance(TimeSpan.FromSeconds(5));
        var result = await running;

        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be(ResilienceErrors.TimeoutCode);
    }

    /// <summary>GIVEN caller cancellation WHEN the operation is running THEN it propagates and is not retried.</summary>
    [Fact]
    public async Task CallerCancellation_ShouldPropagateAndNotRetry()
    {
        var provider = new TestTimeProvider();
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var source = new CancellationTokenSource();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 3, baseDelay: TimeSpan.Zero)
            .Build();

        var running = policy.ExecuteAsync(async ct =>
        {
            calls++;
            started.TrySetResult(true);
            await Task.Delay(Timeout.Infinite, ct);
            return Result<int>.Success(1);
        }, source.Token).AsTask();

        await started.Task;
        source.Cancel();

        await FluentActions.Awaiting(async () => await running)
            .Should().ThrowAsync<OperationCanceledException>();
        calls.Should().Be(1);
    }

    /// <summary>GIVEN caller cancellation WHEN the policy is waiting between retries THEN it propagates.</summary>
    [Fact]
    public async Task CallerCancellation_DuringRetryDelay_ShouldPropagate()
    {
        var provider = new TestTimeProvider();
        using var source = new CancellationTokenSource();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 3, baseDelay: TimeSpan.FromMinutes(1))
            .Build();

        var running = policy.ExecuteAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Failure(Error.Timeout("T")));
        }, source.Token).AsTask();

        await provider.TimerCreated.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        calls.Should().Be(1);
        source.Cancel();

        await FluentActions.Awaiting(async () => await running)
            .Should().ThrowAsync<OperationCanceledException>();
        calls.Should().Be(1);
    }

    /// <summary>GIVEN a throwing operation WHEN executed THEN the exception propagates without retry.</summary>
    [Fact]
    public async Task Exceptions_ShouldPropagateAndNotRetry()
    {
        var provider = new TestTimeProvider();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 3, baseDelay: TimeSpan.Zero)
            .Build();

        await FluentActions.Awaiting(async () => await policy.RunAsync<int>(_ =>
        {
            calls++;
            throw new InvalidOperationException("boom");
        })).Should().ThrowAsync<InvalidOperationException>().WithMessage("boom");

        calls.Should().Be(1);
        provider.RecordedDueTimes.Should().BeEmpty();
    }

    /// <summary>GIVEN a timed operation ignores the token WHEN its wait is abandoned THEN a later fault does not replace the outcome.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Timeout_AbandonedOperationMayFaultLater(bool callerCanceled)
    {
        var provider = new TestTimeProvider();
        using var source = new CancellationTokenSource();
        var pending = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Timeout(TimeSpan.FromSeconds(5))
            .Build();

        var running = policy.ExecuteAsync<int>(_ => pending.Task, source.Token).AsTask();
        try
        {
            if (callerCanceled)
            {
                source.Cancel();
                await FluentActions.Awaiting(async () => await running)
                    .Should().ThrowAsync<OperationCanceledException>();
            }
            else
            {
                provider.Advance(TimeSpan.FromSeconds(5));
                var result = await running;
                result.TryGetError(out var error).Should().BeTrue();
                error.Code.Should().Be(ResilienceErrors.TimeoutCode);
            }

            pending.Task.IsCompleted.Should().BeFalse();
            pending.SetException(new InvalidOperationException("late fault"));
            running.IsCompleted.Should().BeTrue();
        }
        finally
        {
            pending.TrySetResult(Result<int>.Success(1));
        }
    }

    /// <summary>GIVEN a typed timed operation ignores cancellation WHEN its wait is abandoned THEN the mapped outcome is preserved.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TypedTimeout_AbandonedOperationMayFaultLater(bool callerCanceled)
    {
        var provider = new TestTimeProvider();
        using var source = new CancellationTokenSource();
        var pending = new TaskCompletionSource<Result<int, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Timeout(TimeSpan.FromSeconds(5))
            .Build();

        var running = policy.ExecuteAsync<int, string>(_ => pending.Task, error => error.Code,
            cancellationToken: source.Token).AsTask();
        try
        {
            if (callerCanceled)
            {
                source.Cancel();
                await FluentActions.Awaiting(async () => await running)
                    .Should().ThrowAsync<OperationCanceledException>();
            }
            else
            {
                provider.Advance(TimeSpan.FromSeconds(5));
                var result = await running;
                result.TryGetError(out var error).Should().BeTrue();
                error.Should().Be(ResilienceErrors.TimeoutCode);
            }

            pending.Task.IsCompleted.Should().BeFalse();
            pending.SetException(new InvalidOperationException("late fault"));
            running.IsCompleted.Should().BeTrue();
        }
        finally
        {
            pending.TrySetResult(Result<int, string>.Success(1));
        }
    }
}
