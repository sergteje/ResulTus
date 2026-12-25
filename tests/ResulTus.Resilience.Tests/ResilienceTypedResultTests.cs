// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Resilience.Tests;

/// <summary>Typed Result execution, policy error mapping and optional classifiers.</summary>
public class ResilienceTypedResultTests
{
    private readonly record struct TestError(string Code);

    private static Task<Result<int, TestError>> Success(int value)
        => Task.FromResult(Result<int, TestError>.Success(value));

    private static Task<Result<int, TestError>> Failure(string code)
        => Task.FromResult(Result<int, TestError>.Failure(new TestError(code)));

    /// <summary>GIVEN a typed failure WHEN classified retryable THEN retry runs and success is returned.</summary>
    [Fact]
    public async Task Typed_ShouldRetryUsingClassifier()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.FromMilliseconds(25))
            .Build();

        var result = await policy.RunAsync<int, TestError>(
            _ =>
            {
                calls++;
                return calls == 1 ? Failure("T") : Success(11);
            },
            policyErrorFactory: error => new TestError("MAPPED:" + error.Code),
            isRetryable: error => error.Code == "T");

        calls.Should().Be(2);
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(11);
        provider.RecordedDueTimes.Should().Equal(TimeSpan.FromMilliseconds(25));
    }

    /// <summary>GIVEN a typed timeout WHEN it elapses THEN the policy error factory maps the failure.</summary>
    [Fact]
    public async Task Typed_TimeoutShouldMapThroughFactory()
    {
        var provider = new TestTimeProvider();
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Timeout(TimeSpan.FromSeconds(5))
            .Build();

        var running = policy.RunAsync<int, TestError>(
            async ct =>
            {
                started.TrySetResult(true);
                await Task.Delay(Timeout.Infinite, ct);
                return Result<int, TestError>.Success(1);
            },
            error => new TestError(error.Code)).AsTask();

        await started.Task;
        provider.Advance(TimeSpan.FromSeconds(5));
        var result = await running;

        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be(ResilienceErrors.TimeoutCode);
    }

    /// <summary>GIVEN an open circuit WHEN typed execution is attempted THEN the mapped circuit error is returned.</summary>
    [Fact]
    public async Task Typed_CircuitOpenShouldMapThroughFactory()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .CircuitBreaker(failureThreshold: 1, openDuration: TimeSpan.FromSeconds(10))
            .Build();
        var calls = 0;

        var first = await policy.RunAsync<int, TestError>(
            _ =>
            {
                calls++;
                return Failure("T");
            },
            error => new TestError(error.Code),
            error => error.Code == "T");
        first.IsFailure.Should().BeTrue();
        first.TryGetError(out var firstError).Should().BeTrue();
        firstError.Code.Should().Be("T");
        calls.Should().Be(1);

        var rejected = await policy.RunAsync<int, TestError>(
            _ =>
            {
                calls++;
                return Success(1);
            },
            error => new TestError(error.Code),
            error => error.Code == "T");
        rejected.IsFailure.Should().BeTrue();
        rejected.TryGetError(out var rejectedError).Should().BeTrue();
        rejectedError.Code.Should().Be(ResilienceErrors.CircuitOpenCode);
        calls.Should().Be(1);
    }

    /// <summary>GIVEN no classifier WHEN a typed failure occurs THEN it is neither retried nor counted.</summary>
    [Fact]
    public async Task Typed_WithoutClassifierShouldNotRetryOrCount()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 3, baseDelay: TimeSpan.Zero)
            .CircuitBreaker(failureThreshold: 1, openDuration: TimeSpan.FromSeconds(10))
            .Build();

        var result = await policy.RunAsync<int, TestError>(
            _ =>
            {
                calls++;
                return Failure("T");
            },
            error => new TestError(error.Code));

        calls.Should().Be(1);
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("T");

        var next = await policy.RunAsync<int, TestError>(
            _ =>
            {
                calls++;
                return Success(5);
            },
            error => new TestError(error.Code));

        calls.Should().Be(2);
        next.IsSuccess.Should().BeTrue();
        next.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(5);
    }

    /// <summary>GIVEN a half-open typed probe WHEN its classifier throws THEN the next call may probe again.</summary>
    [Fact]
    public async Task Typed_ClassifierExceptionDuringProbeShouldReleaseSlot()
    {
        var provider = new TestTimeProvider();
        var classifierException = new InvalidOperationException("typed classifier");
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .CircuitBreaker(failureThreshold: 1, openDuration: TimeSpan.FromSeconds(10))
            .Build();

        (await policy.RunAsync<int, TestError>(_ => Failure("T"),
            error => new TestError(error.Code), error => error.Code == "T")).IsFailure.Should().BeTrue();
        provider.Advance(TimeSpan.FromSeconds(10));

        var thrown = await FluentActions.Awaiting(async () =>
            await policy.RunAsync<int, TestError>(_ => Failure("THROW"),
                error => new TestError(error.Code), _ => throw classifierException))
            .Should().ThrowAsync<InvalidOperationException>();
        thrown.Which.Should().BeSameAs(classifierException);

        var recovered = await policy.RunAsync<int, TestError>(_ => Success(8),
            error => new TestError(error.Code));
        recovered.IsSuccess.Should().BeTrue();
        (await policy.RunAsync<int, TestError>(_ => Success(9),
            error => new TestError(error.Code))).IsSuccess.Should().BeTrue();
    }


    /// <summary>GIVEN a permitted null failure WHEN classified THEN the classifier chooses whether to retry.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Typed_NullFailure_ShouldInvokeClassifier(bool retryable)
    {
        var calls = 0;
        var classified = 0;
        var policy = new ResiliencePolicyBuilder().Retry(2, TimeSpan.Zero).Build();

        var result = await policy.RunAsync<int, string?>(
            _ => Task.FromResult(++calls == 1
                ? Result<int, string?>.Failure(null)
                : Result<int, string?>.Success(42)),
            policyErrorFactory: error => error.Code,
            isRetryable: error =>
            {
                classified++;
                error.Should().BeNull();
                return retryable;
            });

        classified.Should().Be(1);
        calls.Should().Be(retryable ? 2 : 1);
        result.IsSuccess.Should().Be(retryable);
        if (!retryable)
        {
            result.TryGetError(out var error).Should().BeTrue();
            error.Should().BeNull();
        }
    }
}
