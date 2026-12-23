// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Resilience.Tests;

/// <summary>Tests for typed <c>OnRetry&lt;TError&gt;</c> and <see cref="ResilienceOptions"/>.</summary>
public class ResilienceTypedOnRetryAndOptionsTests
{
    private readonly record struct FirstError(string Code);

    private readonly record struct SecondError(string Code);

    /// <summary>
    /// GIVEN a typed execution that fails transiently and then succeeds
    /// WHEN typed and untyped OnRetry callbacks are configured
    /// THEN the typed callback MUST receive the typed error and metadata, and the untyped callback
    /// MUST not run for the matching typed execution.
    /// </summary>
    [Fact]
    public async Task OnRetryTyped_ShouldCarryTypedErrorAndSkipUntyped()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var typed = new List<RetryAttempt<FirstError>>();
        var untyped = new List<RetryAttempt>();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.FromMilliseconds(25))
            .OnRetry(untyped.Add)
            .OnRetry<FirstError>(typed.Add)
            .Build();

        var result = await policy.RunAsync<int, FirstError>(
            _ =>
            {
                calls++;
                return calls == 1
                    ? Task.FromResult(Result<int, FirstError>.Failure(new FirstError("TRANSIENT")))
                    : Task.FromResult(Result<int, FirstError>.Success(7));
            },
            policyErrorFactory: error => new FirstError("MAPPED:" + error.Code),
            isRetryable: error => error.Code == "TRANSIENT");

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(7);
        typed.Should().ContainSingle();
        typed[0].Attempt.Should().Be(1);
        typed[0].NextAttempt.Should().Be(2);
        typed[0].MaxAttempts.Should().Be(2);
        typed[0].Delay.Should().Be(TimeSpan.FromMilliseconds(25));
        typed[0].Error.Should().Be(new FirstError("TRANSIENT"));
        untyped.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN a typed callback for one error type and an untyped callback
    /// WHEN a typed execution uses another error type and a unit execution runs
    /// THEN the untyped callback MUST run for both, while the non-matching typed execution keeps
    /// the untyped retry metadata with a null error.
    /// </summary>
    [Fact]
    public async Task OnRetryTyped_NonMatchingTypeAndUnitTier_ShouldFallBackToUntyped()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var typed = new List<RetryAttempt<FirstError>>();
        var untyped = new List<RetryAttempt>();
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero)
            .OnRetry(untyped.Add)
            .OnRetry<FirstError>(typed.Add)
            .Build();

        await policy.RunAsync<int, SecondError>(
            _ =>
            {
                calls++;
                return calls == 1
                    ? Task.FromResult(Result<int, SecondError>.Failure(new SecondError("RETRY")))
                    : Task.FromResult(Result<int, SecondError>.Success(1));
            },
            policyErrorFactory: error => new SecondError("MAPPED:" + error.Code),
            isRetryable: error => error.Code == "RETRY");

        var unitCalls = 0;
        await policy.RunAsync(_ =>
        {
            unitCalls++;
            return unitCalls == 1
                ? Task.FromResult(Result.Failure(Error.Timeout("UNIT")))
                : Task.FromResult(Result.Success());
        });

        typed.Should().BeEmpty();
        untyped.Should().HaveCount(2);
        untyped[0].Error.Should().BeNull();
        untyped[1].Error.Should().Be(Error.Timeout("UNIT"));
    }

    /// <summary>
    /// GIVEN options with retry values
    /// WHEN <c>Configure</c> applies them to the builder
    /// THEN the policy MUST use those values, and null or out-of-range options MUST be rejected.
    /// </summary>
    [Fact]
    public async Task Configure_ShouldApplyRetryOptionsAndValidate()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var calls = 0;
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .Configure(new ResilienceOptions
            {
                RetryMaxAttempts = 2,
                RetryBaseDelay = TimeSpan.FromMilliseconds(25),
                RetryBackoffFactor = 2.0,
                RetryMaxDelay = TimeSpan.FromSeconds(1),
            })
            .Build();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return calls == 1
                ? Task.FromResult(Result<int>.Failure(Error.Timeout("T")))
                : Task.FromResult(Result<int>.Success(10));
        });

        calls.Should().Be(2);
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(10);
        provider.RecordedDueTimes.Should().Equal(TimeSpan.FromMilliseconds(25));

        var builder = new ResiliencePolicyBuilder();
        FluentActions.Invoking(() => builder.Configure(null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => builder.Configure(new ResilienceOptions { RetryMaxAttempts = 0 }))
            .Should().Throw<ArgumentOutOfRangeException>().WithParameterName("maxAttempts");
        FluentActions.Invoking(() => builder.Configure(new ResilienceOptions { RateLimitPermitLimit = 1 }))
            .Should().Throw<ArgumentOutOfRangeException>().WithParameterName("window");
        FluentActions.Invoking(() => builder.OnRetry((Action<RetryAttempt<FirstError>>)null!))
            .Should().Throw<ArgumentNullException>().WithParameterName("onRetry");
    }
}
