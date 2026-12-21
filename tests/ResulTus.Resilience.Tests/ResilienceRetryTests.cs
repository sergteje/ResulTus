// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Resilience.Tests;

/// <summary>Retry attempts, exponential backoff and transient classification.</summary>
public class ResilienceRetryTests
{
    private static Task<Result<int>> TimeoutFailure() => Task.FromResult(Result<int>.Failure(Error.Timeout("T")));

    private static Task<Result<int>> Success(int value) => Task.FromResult(Result<int>.Success(value));

    /// <summary>GIVEN transient failures WHEN an attempt succeeds THEN retries stop and delays grow exponentially.</summary>
    [Fact]
    public async Task Retry_ShouldStopAtFirstSuccessAndRecordExponentialDelays()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 4, baseDelay: TimeSpan.FromMilliseconds(100), backoffFactor: 2.0, maxDelay: TimeSpan.FromSeconds(1))
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return calls < 3 ? TimeoutFailure() : Success(42);
        });

        calls.Should().Be(3);
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(42);
        provider.RecordedDueTimes.Should().Equal(
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(200));
    }

    /// <summary>GIVEN a retry delay cap WHEN attempts keep failing THEN delays are clamped to the cap.</summary>
    [Fact]
    public async Task Retry_ShouldCapDelayAtMaxDelay()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 4, baseDelay: TimeSpan.FromMilliseconds(100), backoffFactor: 2.0, maxDelay: TimeSpan.FromMilliseconds(150))
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return TimeoutFailure();
        });

        calls.Should().Be(4);
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("T");
        provider.RecordedDueTimes.Should().Equal(
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(150),
            TimeSpan.FromMilliseconds(150));
    }

    /// <summary>GIVEN a non-transient failure WHEN executed THEN there is no retry or delay.</summary>
    [Fact]
    public async Task Retry_ShouldNotRetryNonTransientFailure()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 3, baseDelay: TimeSpan.FromMilliseconds(100))
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Failure(Error.Validation("BAD")));
        });

        calls.Should().Be(1);
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("BAD");
        provider.RecordedDueTimes.Should().BeEmpty();
    }

    /// <summary>GIVEN a custom classifier WHEN it accepts a failure THEN retry follows that classification.</summary>
    [Fact]
    public async Task Retry_ShouldUseTheConfiguredTransientClassifier()
    {
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTransientClassifier(static error => error.Code == "RETRY")
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero)
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return calls == 1
                ? Task.FromResult(Result<int>.Failure(Error.Failure("RETRY")))
                : Success(7);
        });

        calls.Should().Be(2);
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(7);

        var permanentCalls = 0;
        var permanent = await policy.RunAsync(_ =>
        {
            permanentCalls++;
            return Task.FromResult(Result<int>.Failure(Error.Failure("PERMANENT")));
        });

        permanentCalls.Should().Be(1);
        permanent.IsFailure.Should().BeTrue();
    }

    /// <summary>GIVEN maxAttempts 1 WHEN the operation fails transiently THEN it runs once.</summary>
    [Fact]
    public async Task Retry_WithSingleAttempt_ShouldNotRetry()
    {
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .Retry(maxAttempts: 1, baseDelay: TimeSpan.FromSeconds(1))
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return TimeoutFailure();
        });

        calls.Should().Be(1);
        result.IsFailure.Should().BeTrue();
    }

    /// <summary>GIVEN a zero base delay WHEN retrying THEN no delay timer is scheduled.</summary>
    [Fact]
    public async Task Retry_WithZeroBaseDelay_ShouldNotWait()
    {
        var provider = new TestTimeProvider();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero)
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return calls == 1 ? TimeoutFailure() : Success(1);
        });

        calls.Should().Be(2);
        result.IsSuccess.Should().BeTrue();
        provider.RecordedDueTimes.Should().BeEmpty();
    }

    /// <summary>GIVEN the unit result overload WHEN retried THEN success and failure flow through.</summary>
    [Fact]
    public async Task Retry_ShouldWorkForUnitResult()
    {
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero)
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return calls == 1
                ? Task.FromResult(Result.Failure(Error.Timeout("T")))
                : Task.FromResult(Result.Success());
        });

        calls.Should().Be(2);
        result.IsSuccess.Should().BeTrue();

        var failed = await policy.RunAsync(_ => Task.FromResult(Result.Failure(Error.Timeout("T"))));
        failed.IsFailure.Should().BeTrue();
        failed.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("T");
    }
}
