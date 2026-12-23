// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Resilience.Tests;

/// <summary>Tests for the <c>OnRetry</c> notification hook and <see cref="RetryAttempt"/>.</summary>
public class ResilienceOnRetryTests
{
    private readonly record struct TestError(string Code);

    private static Task<Result<int>> TransientFailure()
        => Task.FromResult(Result<int>.Failure(Error.Timeout("T")));

    private static Task<Result<int>> Success(int value)
        => Task.FromResult(Result<int>.Success(value));

    /// <summary>
    /// GIVEN a transient operation that exhausts its attempts
    /// WHEN <c>OnRetry</c> is configured
    /// THEN it MUST run once per retry with the failed attempt, maximum, computed delay, next
    /// attempt and carried error, and MUST NOT run after the final attempt.
    /// </summary>
    [Fact]
    public async Task OnRetry_ShouldReportEveryRetryWithAttemptMaxDelayAndError()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var attempts = new List<RetryAttempt>();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 3, baseDelay: TimeSpan.FromMilliseconds(100), backoffFactor: 2.0, maxDelay: TimeSpan.FromSeconds(1))
            .OnRetry(attempts.Add)
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return TransientFailure();
        });

        calls.Should().Be(3);
        result.IsFailure.Should().BeTrue();
        attempts.Should().HaveCount(2);
        attempts[0].Attempt.Should().Be(1);
        attempts[0].NextAttempt.Should().Be(2);
        attempts[0].MaxAttempts.Should().Be(3);
        attempts[0].Delay.Should().Be(TimeSpan.FromMilliseconds(100));
        attempts[0].Error.Should().Be(Error.Timeout("T"));
        attempts[1].Attempt.Should().Be(2);
        attempts[1].NextAttempt.Should().Be(3);
        attempts[1].MaxAttempts.Should().Be(3);
        attempts[1].Delay.Should().Be(TimeSpan.FromMilliseconds(200));
        attempts[1].Error.Should().Be(Error.Timeout("T"));
        provider.RecordedDueTimes.Should().Equal(
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(200));
    }

    /// <summary>
    /// GIVEN success, a non-transient failure and a single-attempt policy
    /// WHEN <c>OnRetry</c> is configured
    /// THEN it MUST NOT run in any of those cases.
    /// </summary>
    [Fact]
    public async Task OnRetry_ShouldNotRunWhenNoRetryHappens()
    {
        var attempts = new List<RetryAttempt>();
        var policy = new ResiliencePolicyBuilder()
            .Retry(maxAttempts: 3, baseDelay: TimeSpan.FromMilliseconds(100))
            .OnRetry(attempts.Add)
            .Build();

        var success = await policy.RunAsync(_ => Success(1));
        success.IsSuccess.Should().BeTrue();

        var permanent = await policy.RunAsync(
            _ => Task.FromResult(Result<int>.Failure(Error.Validation("BAD"))));
        permanent.IsFailure.Should().BeTrue();

        var single = await new ResiliencePolicyBuilder()
            .Retry(maxAttempts: 1, baseDelay: TimeSpan.FromMilliseconds(100))
            .OnRetry(attempts.Add)
            .Build()
            .RunAsync(_ => TransientFailure());
        single.IsFailure.Should().BeTrue();

        attempts.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN a unit result that fails transiently and then succeeds
    /// WHEN <c>OnRetry</c> is configured
    /// THEN the callback MUST carry the failed error and a zero computed delay.
    /// </summary>
    [Fact]
    public async Task OnRetry_UnitResult_ShouldCarryTheError()
    {
        var attempts = new List<RetryAttempt>();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero)
            .OnRetry(attempts.Add)
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return calls == 1
                ? Task.FromResult(Result.Failure(Error.Timeout("UNIT")))
                : Task.FromResult(Result.Success());
        });

        result.IsSuccess.Should().BeTrue();
        attempts.Should().ContainSingle();
        attempts[0].Attempt.Should().Be(1);
        attempts[0].MaxAttempts.Should().Be(2);
        attempts[0].Delay.Should().Be(TimeSpan.Zero);
        attempts[0].Error.Should().Be(Error.Timeout("UNIT"));
    }

    /// <summary>
    /// GIVEN a <c>ValueTask</c> operation that fails transiently once
    /// WHEN <c>OnRetry</c> is configured
    /// THEN the callback MUST run for the retry on the <c>ExecuteValueTaskAsync</c> path.
    /// </summary>
    [Fact]
    public async Task OnRetry_ValueTaskExecution_ShouldInvokeCallback()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var attempts = new List<RetryAttempt>();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.FromMilliseconds(25))
            .OnRetry(attempts.Add)
            .Build();

        var result = await policy.ExecuteValueTaskAsync(
            _ =>
            {
                calls++;
                return calls == 1
                    ? new ValueTask<Result<int>>(Result<int>.Failure(Error.Timeout("VT")))
                    : new ValueTask<Result<int>>(Result<int>.Success(5));
            },
            TestContext.Current.CancellationToken);

        calls.Should().Be(2);
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(5);
        attempts.Should().ContainSingle();
        attempts[0].Error.Should().Be(Error.Timeout("VT"));
    }

    /// <summary>
    /// GIVEN a typed result that fails with a retryable error and then succeeds
    /// WHEN <c>OnRetry</c> is configured
    /// THEN the callback MUST receive the retry metadata with a <c>null</c> untyped error and the
    /// policy MUST NOT invoke <c>policyErrorFactory</c> just to fill the callback.
    /// </summary>
    [Fact]
    public async Task OnRetry_TypedResult_ShouldReportMetadataWithoutProjectingError()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var attempts = new List<RetryAttempt>();
        var factoryCalls = 0;
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.FromMilliseconds(25))
            .OnRetry(attempts.Add)
            .Build();

        var result = await policy.RunAsync<int, TestError>(
            _ =>
            {
                calls++;
                return calls == 1
                    ? Task.FromResult(Result<int, TestError>.Failure(new TestError("T")))
                    : Task.FromResult(Result<int, TestError>.Success(9));
            },
            policyErrorFactory: error =>
            {
                factoryCalls++;
                return new TestError("MAPPED:" + error.Code);
            },
            isRetryable: error => error.Code == "T");

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(9);
        attempts.Should().ContainSingle();
        attempts[0].Attempt.Should().Be(1);
        attempts[0].NextAttempt.Should().Be(2);
        attempts[0].MaxAttempts.Should().Be(2);
        attempts[0].Delay.Should().Be(TimeSpan.FromMilliseconds(25));
        attempts[0].Error.Should().BeNull();
        factoryCalls.Should().Be(0);
    }

    /// <summary>
    /// GIVEN a retry delay scheduled through the clock
    /// WHEN the operation fails transiently once
    /// THEN the callback MUST run before the delay timer is created, and the retry MUST wait for
    /// the clock to advance before running.
    /// </summary>
    [Fact]
    public async Task OnRetry_ShouldRunBeforeTheDelayTimerIsCreated()
    {
        var provider = new TestTimeProvider();
        var attempts = new List<RetryAttempt>();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.FromMilliseconds(100))
            .OnRetry(attempts.Add)
            .Build();

        var running = policy.ExecuteAsync(
            _ =>
            {
                calls++;
                return calls == 1 ? TransientFailure() : Success(1);
            },
            TestContext.Current.CancellationToken).AsTask();

        await provider.TimerCreated.Task.WaitAsync(TestContext.Current.CancellationToken);

        attempts.Should().ContainSingle();
        running.IsCompleted.Should().BeFalse();

        provider.Advance(TimeSpan.FromMilliseconds(100));
        var result = await running;

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(1);
        calls.Should().Be(2);
    }

    /// <summary>
    /// GIVEN an <c>OnRetry</c> callback that throws
    /// WHEN a transient failure would retry
    /// THEN the exception MUST propagate unchanged and no delay or second attempt MUST happen.
    /// </summary>
    [Fact]
    public async Task OnRetry_CallbackThrows_ShouldPropagateWithoutDelay()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 3, baseDelay: TimeSpan.FromMilliseconds(100))
            .OnRetry(_ => throw new InvalidOperationException("callback failed"))
            .Build();

        Func<Task> act = async () => await policy.RunAsync(_ =>
        {
            calls++;
            return TransientFailure();
        });

        (await act.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("callback failed");
        calls.Should().Be(1);
        provider.RecordedDueTimes.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN a later <c>OnRetry</c> configuration
    /// WHEN the builder is configured twice and built
    /// THEN the last callback MUST replace the earlier one, and builder call order relative to
    /// <c>Retry</c> MUST not matter.
    /// </summary>
    [Fact]
    public async Task OnRetry_CalledTwice_ShouldUseTheLastCallback()
    {
        var first = 0;
        var second = 0;
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .OnRetry(_ => first++)
            .OnRetry(_ => second++)
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero)
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return calls == 1 ? TransientFailure() : Success(1);
        });

        result.IsSuccess.Should().BeTrue();
        first.Should().Be(0);
        second.Should().Be(1);
    }

    /// <summary>
    /// GIVEN a <c>null</c> callback
    /// WHEN <c>OnRetry</c> is called
    /// THEN it MUST throw <see cref="ArgumentNullException"/> naming <c>onRetry</c>.
    /// </summary>
    [Fact]
    public void OnRetry_WithNullCallback_ShouldThrow()
    {
        Action act = () => new ResiliencePolicyBuilder().OnRetry(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("onRetry");
    }
}
