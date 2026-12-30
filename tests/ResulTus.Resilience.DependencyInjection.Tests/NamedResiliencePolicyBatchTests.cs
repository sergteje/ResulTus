// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience.DependencyInjection.Tests;

/// <summary>Tests the opt-in, typed named policy startup registration.</summary>
public class NamedResiliencePolicyBatchTests
{
    private sealed record SampleRequest;

    /// <summary>GIVEN valid typed named options, WHEN the batch succeeds, THEN policies resolve
    /// as separate keyed singletons and an existing registration wins.</summary>
    [Fact]
    public void Batch_ShouldRegisterIndependentSingletonsAndPreserveExistingKey()
    {
        var services = new ServiceCollection();
        var existing = new ResiliencePolicyBuilder().Build();
        services.AddResiliencePolicy("existing", existing);
        services.AddResiliencePolicy(new ResilienceOptions());
        services.AddResiliencePolicy<SampleRequest>(new ResilienceOptions());

        var options = new Dictionary<string, ResilienceOptions>
        {
            ["existing"] = new() { RetryMaxAttempts = 2 },
            ["retry"] = new() { RetryMaxAttempts = 2, RetryBaseDelay = TimeSpan.Zero },
            ["circuit"] = new() { CircuitBreakerFailureThreshold = 3, CircuitBreakerOpenDuration = TimeSpan.FromSeconds(5) },
        };

        var registered = services.TryAddNamedResiliencePolicies(options);
        Assert.True(registered.TryGetValue(out var returned));
        Assert.Same(services, returned);

        using var provider = services.BuildServiceProvider();
        Assert.Same(existing, provider.GetRequiredKeyedService<ResiliencePolicy>("existing"));
        var retry = provider.GetRequiredKeyedService<ResiliencePolicy>("retry");
        var circuit = provider.GetRequiredKeyedService<ResiliencePolicy>("circuit");
        Assert.Same(retry, provider.GetRequiredKeyedService<ResiliencePolicy>("retry"));
        Assert.Same(circuit, provider.GetRequiredKeyedService<ResiliencePolicy>("circuit"));
        new[]
        {
            existing, retry, circuit, provider.GetRequiredService<ResiliencePolicy>(),
            provider.GetRequiredKeyedService<ResiliencePolicy>(typeof(SampleRequest)),
        }.Should().OnlyHaveUniqueItems();
    }

    /// <summary>GIVEN mixed valid and invalid options, THEN the first recognized issue from each
    /// invalid policy is returned, and no existing or new registration is changed.</summary>
    [Fact]
    public void Batch_ShouldReportIssuesInOrderWithoutChangingDescriptors()
    {
        var services = new ServiceCollection();
        var existing = new ResiliencePolicyBuilder().Build();
        services.AddResiliencePolicy("occupied", existing);
        var descriptors = services.ToArray();

        var policies = new Dictionary<string, ResilienceOptions>
        {
            ["valid-before"] = new(),
            ["invalid-retry"] = new()
            {
                RetryMaxAttempts = 0,
                Timeout = TimeSpan.Zero,
                TelemetryName = "synthetic-option-value-not-in-diagnostics",
            },
            ["invalid-deadline"] = new() { Deadline = TimeSpan.Zero },
            ["occupied"] = new() { CircuitBreakerFailureThreshold = 2 },
            [" "] = new(),
            ["missing-options"] = null!,
            ["valid-after"] = new(),
        };

        var registered = services.TryAddNamedResiliencePolicies(policies);
        Assert.True(registered.TryGetError(out var issues));
        Assert.NotNull(issues);
        Assert.Equal(
            new ResiliencePolicyConfigurationIssue[]
            {
                new("invalid-retry", nameof(ResilienceOptions.RetryMaxAttempts)),
                new("invalid-deadline", nameof(ResilienceOptions.Deadline)),
                new("occupied", nameof(ResilienceOptions.CircuitBreakerOpenDuration)),
                new(string.Empty, "Name"),
                new("missing-options", "Options"),
            }, issues);

        services.Should().Equal(descriptors);
        using var provider = services.BuildServiceProvider();
        Assert.Same(existing, provider.GetRequiredKeyedService<ResiliencePolicy>("occupied"));
        Assert.Null(provider.GetKeyedService<ResiliencePolicy>("valid-before"));
        Assert.Null(provider.GetKeyedService<ResiliencePolicy>("valid-after"));
        Assert.Null(provider.GetKeyedService<ResiliencePolicy>("invalid-retry"));
        Assert.Null(provider.GetKeyedService<ResiliencePolicy>("invalid-deadline"));
    }

    /// <summary>GIVEN every supported builder field failure, THEN the diagnostic field is the
    /// corresponding public options property and no configured value is present.</summary>
    [Fact]
    public void Batch_ShouldMapEveryRecognizedBuilderField()
    {
        var policies = new Dictionary<string, ResilienceOptions>
        {
            [nameof(ResilienceOptions.RetryMaxAttempts)] = new() { RetryMaxAttempts = 0 },
            [nameof(ResilienceOptions.RetryBaseDelay)] = new() { RetryBaseDelay = TimeSpan.FromTicks(-1) },
            [nameof(ResilienceOptions.RetryBackoffFactor)] = new() { RetryBackoffFactor = double.NaN },
            [nameof(ResilienceOptions.RetryMaxDelay)] = new() { RetryMaxDelay = TimeSpan.Zero },
            [nameof(ResilienceOptions.Timeout)] = new() { Timeout = TimeSpan.Zero },
            [nameof(ResilienceOptions.Deadline)] = new() { Deadline = TimeSpan.Zero },
            [nameof(ResilienceOptions.CircuitBreakerFailureThreshold)] = new() { CircuitBreakerOpenDuration = TimeSpan.FromSeconds(1) },
            [nameof(ResilienceOptions.CircuitBreakerOpenDuration)] = new() { CircuitBreakerFailureThreshold = 1 },
            [nameof(ResilienceOptions.HedgeMaxAttempts)] = new() { HedgeMaxAttempts = 0 },
            [nameof(ResilienceOptions.HedgeDelay)] = new() { HedgeDelay = TimeSpan.FromTicks(-1) },
            [nameof(ResilienceOptions.RateLimitPermitLimit)] = new() { RateLimitWindow = TimeSpan.FromSeconds(1) },
            [nameof(ResilienceOptions.RateLimitWindow)] = new() { RateLimitPermitLimit = 1 },
            [nameof(ResilienceOptions.RateLimitQueueLimit)] = new()
            {
                RateLimitPermitLimit = 1,
                RateLimitWindow = TimeSpan.FromSeconds(1),
                RateLimitQueueLimit = -1,
            },
            [nameof(ResilienceOptions.TelemetryName)] = new() { TelemetryName = " " },
        };

        var services = new ServiceCollection();
        var registered = services.TryAddNamedResiliencePolicies(policies);
        Assert.True(registered.TryGetError(out var issues));
        Assert.NotNull(issues);
        Assert.Equal(policies.Keys.Select(name => new ResiliencePolicyConfigurationIssue(name, name)), issues);
        Assert.Empty(services);
    }

    /// <summary>GIVEN an empty batch, THEN registration is a successful no-op; null method
    /// arguments are still programming errors.</summary>
    [Fact]
    public void Batch_ShouldAcceptEmptyAndRejectNullArguments()
    {
        var services = new ServiceCollection();
        var empty = new Dictionary<string, ResilienceOptions>();

        Assert.True(services.TryAddNamedResiliencePolicies(empty).TryGetValue(out var returned));
        Assert.Same(services, returned);
        Assert.Empty(services);
        Assert.Throws<ArgumentNullException>(() =>
            ResilienceServiceCollectionExtensions.TryAddNamedResiliencePolicies(null!, empty));
        Assert.Throws<ArgumentNullException>(() => services.TryAddNamedResiliencePolicies(null!));
    }
}
