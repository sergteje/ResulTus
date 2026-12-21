// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience.Tests;

/// <summary>Resilience error factories, default classification and builder validation.</summary>
public class ResilienceErrorsAndBuilderTests
{
    /// <summary>GIVEN the policy errors WHEN created THEN codes, types and defaults are fixed.</summary>
    [Fact]
    public void Errors_ShouldExposeFixedCodesAndClassification()
    {
        var timeout = ResilienceErrors.Timeout();
        timeout.Code.Should().Be("Resilience.Timeout");
        timeout.Code.Should().Be(ResilienceErrors.TimeoutCode);
        timeout.Type.Should().Be(ErrorType.Timeout);
        timeout.Message.Should().NotBeNullOrEmpty();

        var open = ResilienceErrors.CircuitOpen();
        open.Code.Should().Be("Resilience.CircuitOpen");
        open.Code.Should().Be(ResilienceErrors.CircuitOpenCode);
        open.Type.Should().Be(ErrorType.Failure);
        open.Message.Should().NotBeNullOrEmpty();

        var limited = ResilienceErrors.RateLimited();
        limited.Code.Should().Be("Resilience.RateLimited");
        limited.Code.Should().Be(ResilienceErrors.RateLimitedCode);
        limited.Type.Should().Be(ErrorType.Failure);
        limited.Message.Should().NotBeNullOrEmpty();

        ResilienceErrors.IsTransient(timeout).Should().BeTrue();
        ResilienceErrors.IsTransient(Error.Unexpected("E")).Should().BeTrue();
        ResilienceErrors.IsTransient(Error.Timeout("E")).Should().BeTrue();
        ResilienceErrors.IsTransient(Error.Failure("E")).Should().BeFalse();
        ResilienceErrors.IsTransient(Error.Validation("E")).Should().BeFalse();
        ResilienceErrors.IsTransient(Error.NotFound("E")).Should().BeFalse();
        ResilienceErrors.IsTransient(Error.Conflict("E")).Should().BeFalse();
        ResilienceErrors.IsTransient(Error.Unauthorized("E")).Should().BeFalse();
        ResilienceErrors.IsTransient(Error.Forbidden("E")).Should().BeFalse();
        ResilienceErrors.IsTransient(Error.Cancelled("E")).Should().BeFalse();
        ResilienceErrors.IsTransient(Error.None).Should().BeFalse();
    }

    /// <summary>GIVEN invalid builder options WHEN configured THEN each is rejected immediately.</summary>
    [Fact]
    public void Builder_ShouldRejectInvalidOptions()
    {
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().Retry(0))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().Retry(2, TimeSpan.FromMilliseconds(-1)))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().Retry(2, TimeSpan.Zero, 0.5))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().Retry(2, TimeSpan.Zero, double.NaN))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().Retry(2, TimeSpan.Zero, double.PositiveInfinity))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().Retry(2, TimeSpan.FromSeconds(2), 2.0, TimeSpan.FromSeconds(1)))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().Timeout(TimeSpan.Zero))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().Timeout(TimeSpan.FromSeconds(-1)))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().CircuitBreaker(0, TimeSpan.FromSeconds(1)))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().CircuitBreaker(1, TimeSpan.Zero))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().CircuitBreaker(1, TimeSpan.FromSeconds(-1)))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().Hedge(0, TimeSpan.Zero))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().Hedge(2, TimeSpan.FromMilliseconds(-1)))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().RateLimit(0, TimeSpan.FromSeconds(1)))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().RateLimit(1, TimeSpan.Zero))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().RateLimit(1, TimeSpan.FromSeconds(1), -1))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().WithTelemetry(" "))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().WithTelemetry(null!))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().WithTransientClassifier(null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new ResiliencePolicyBuilder().WithTimeProvider(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN a policy with no configured rules WHEN executed THEN it passes through.</summary>
    [Fact]
    public async Task EmptyPolicy_ShouldPassThrough()
    {
        var policy = new ResiliencePolicyBuilder().Build();
        var calls = 0;

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(5));
        });

        calls.Should().Be(1);
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(5);

        var unit = await policy.RunAsync(_ => Task.FromResult(Result.Success()));
        unit.IsSuccess.Should().BeTrue();
    }

    /// <summary>GIVEN a null operation WHEN executed THEN each overload rejects it.</summary>
    [Fact]
    public void ExecuteAsync_ShouldRejectNullOperation()
    {
        var policy = new ResiliencePolicyBuilder().Build();

        FluentActions.Invoking(() =>
            {
                _ = policy.ExecuteAsync<int>((Func<CancellationToken, Task<Result<int>>>)null!);
            }).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() =>
            {
                _ = policy.ExecuteAsync((Func<CancellationToken, Task<Result>>)null!);
            }).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() =>
            {
                _ = policy.ExecuteAsync<int, string>(null!, static _ => "mapped");
            }).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() =>
            {
                _ = policy.ExecuteAsync<int, string>(
                    static _ => Task.FromResult(Result<int, string>.Success(1)),
                    null!);
            }).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() =>
            {
                _ = policy.ExecuteValueTaskAsync<int>((Func<CancellationToken, ValueTask<Result<int>>>)null!);
            }).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() =>
            {
                _ = policy.ExecuteValueTaskAsync((Func<CancellationToken, ValueTask<Result>>)null!);
            }).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() =>
            {
                _ = policy.ExecuteValueTaskAsync<int, string>(null!, static _ => "mapped");
            }).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() =>
            {
                _ = policy.ExecuteValueTaskAsync<int, string>(
                    static _ => new ValueTask<Result<int, string>>(Result<int, string>.Success(1)),
                    null!);
            }).Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN ValueTask operations WHEN executed THEN every result shape flows through.</summary>
    [Fact]
    public async Task ExecuteValueTaskAsync_ShouldExecuteAllResultShapes()
    {
        var policy = new ResiliencePolicyBuilder().Build();
        var token = TestContext.Current.CancellationToken;

        var value = await policy.ExecuteValueTaskAsync<int>(
            _ => new ValueTask<Result<int>>(Result<int>.Success(1)),
            token);
        value.TryGetValue(out var payload).Should().BeTrue();
        payload.Should().Be(1);

        var unit = await policy.ExecuteValueTaskAsync(
            _ => new ValueTask<Result>(Result.Success()),
            token);
        unit.IsSuccess.Should().BeTrue();

        var typed = await policy.ExecuteValueTaskAsync<int, string>(
            _ => new ValueTask<Result<int, string>>(Result<int, string>.Success(2)),
            static _ => "mapped",
            null,
            token);
        typed.TryGetValue(out var typedValue).Should().BeTrue();
        typedValue.Should().Be(2);
    }
}
