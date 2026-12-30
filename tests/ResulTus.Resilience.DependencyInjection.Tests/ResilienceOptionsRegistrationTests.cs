// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace ResulTus.Resilience.DependencyInjection.Tests;

/// <summary>
/// Tests for the options, configuration-section and per-request policy registrations.
/// </summary>
public class ResilienceOptionsRegistrationTests
{
    private sealed record SampleRequest;

    private sealed record OtherRequest;

    private sealed record FactoryRequest;

    private sealed record ConfiguredRequest;

    private sealed record OptionsRequest;

    /// <summary>
    /// GIVEN default, named and per-request registrations using options, IOptions and
    /// configuration sections
    /// WHEN the policies are resolved
    /// THEN each registration MUST produce its own configured singleton and no request type may
    /// share another's policy.
    /// </summary>
    [Fact]
    public async Task OptionsRegistrations_ShouldConfigureIndependentPolicies()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["resilience:RetryMaxAttempts"] = "2",
                ["resilience:RetryBaseDelay"] = "00:00:00.025",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddResiliencePolicy(new ResilienceOptions
        {
            RetryMaxAttempts = 1,
            RetryBaseDelay = TimeSpan.Zero,
        });
        services.AddResiliencePolicy("named", Options.Create(new ResilienceOptions
        {
            Timeout = TimeSpan.FromSeconds(1),
        }));
        services.AddResiliencePolicy<SampleRequest>(configuration.GetSection("resilience"));
        services.AddResiliencePolicy<OtherRequest>(new ResilienceOptions { RetryMaxAttempts = 1 });
        services.AddResiliencePolicy<FactoryRequest>(provider =>
        {
            _ = provider;
            return new ResiliencePolicyBuilder().Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero).Build();
        });

        using var provider = services.BuildServiceProvider();
        var defaultPolicy = provider.GetRequiredService<ResiliencePolicy>();
        var namedPolicy = provider.GetRequiredKeyedService<ResiliencePolicy>("named");
        var samplePolicy = provider.GetRequiredKeyedService<ResiliencePolicy>(typeof(SampleRequest));
        var otherPolicy = provider.GetRequiredKeyedService<ResiliencePolicy>(typeof(OtherRequest));
        var factoryPolicy = provider.GetRequiredKeyedService<ResiliencePolicy>(typeof(FactoryRequest));

        new[] { defaultPolicy, namedPolicy, samplePolicy, otherPolicy, factoryPolicy }
            .Should().OnlyHaveUniqueItems();

        var calls = 0;
        var result = await samplePolicy.ExecuteAsync(async token =>
        {
            calls++;
            await Task.Yield();
            return calls == 1
                ? Result<int>.Failure(Error.Timeout("T"))
                : Result<int>.Success(3);
        }, TestContext.Current.CancellationToken);
        calls.Should().Be(2);
        result.GetValueOrDefault().Should().Be(3);

        var namedCalls = 0;
        var namedResult = await namedPolicy.ExecuteAsync(_ =>
        {
            namedCalls++;
            return Task.FromResult(Result<string>.Success("ok"));
        }, TestContext.Current.CancellationToken);
        namedCalls.Should().Be(1);
        namedResult.GetValueOrDefault().Should().Be("ok");
    }

    /// <summary>
    /// GIVEN the remaining options, IOptions and section overloads
    /// WHEN each registration is resolved
    /// THEN each MUST register a usable default, named or per-request policy singleton.
    /// </summary>
    [Fact]
    public void OptionsRegistrations_ShouldCoverEveryOverload()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["resilience:RetryMaxAttempts"] = "1",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddResiliencePolicy(Options.Create(new ResilienceOptions { Timeout = TimeSpan.FromSeconds(1) }));
        services.AddResiliencePolicy(configuration.GetSection("resilience"));
        services.AddResiliencePolicy("namedOptions", new ResilienceOptions { RetryMaxAttempts = 1 });
        services.AddResiliencePolicy("namedSection", configuration.GetSection("resilience"));
        services.AddResiliencePolicy<ConfiguredRequest>(builder => builder.Retry(maxAttempts: 1));
        services.AddResiliencePolicy<OptionsRequest>(Options.Create(new ResilienceOptions { RetryMaxAttempts = 1 }));

        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<ResiliencePolicy>().Should().NotBeNull();
        provider.GetRequiredKeyedService<ResiliencePolicy>("namedOptions").Should().NotBeNull();
        provider.GetRequiredKeyedService<ResiliencePolicy>("namedSection").Should().NotBeNull();
        provider.GetRequiredKeyedService<ResiliencePolicy>(typeof(ConfiguredRequest)).Should().NotBeNull();
        provider.GetRequiredKeyedService<ResiliencePolicy>(typeof(OptionsRequest)).Should().NotBeNull();
    }

    /// <summary>
    /// GIVEN option and section registrations with invalid inputs
    /// WHEN the helpers are called
    /// THEN they MUST reject null arguments and out-of-range values eagerly.
    /// </summary>
    [Fact]
    public void OptionsRegistrations_ShouldRejectInvalidArguments()
    {
        IServiceCollection services = new ServiceCollection();
        var section = new ConfigurationBuilder().AddInMemoryCollection().Build().GetSection("missing");

        FluentActions.Invoking(() => ResilienceServiceCollectionExtensions.AddResiliencePolicy(
                null!, new ResilienceOptions()))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy((ResilienceOptions)null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy((IOptions<ResilienceOptions>)null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy((IConfigurationSection)null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy("named", (ResilienceOptions)null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy(" ", new ResilienceOptions()))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy<SampleRequest>((Action<ResiliencePolicyBuilder>)null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy<SampleRequest>((Func<IServiceProvider, ResiliencePolicy>)null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy<SampleRequest>(new ResilienceOptions { RetryMaxAttempts = 0 }))
            .Should().Throw<ArgumentOutOfRangeException>();
        _ = section;
    }

    /// <summary>GIVEN an out-of-range timer duration THEN DI options and bound configuration reject it eagerly.</summary>
    [Fact]
    public void OptionsRegistrations_ShouldRejectUnsupportedTimerDuration()
    {
        var tooLong = TimeSpan.FromMilliseconds(4_294_967_295);
        var services = new ServiceCollection();
        var options = new ResilienceOptions { Timeout = tooLong };
        var section = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["resilience:Timeout"] = tooLong.ToString("c"),
            })
            .Build().GetSection("resilience");

        Assert.Equal("timeout", Assert.Throws<ArgumentOutOfRangeException>(
            () => services.AddResiliencePolicy(options)).ParamName);
        Assert.Equal("timeout", Assert.Throws<ArgumentOutOfRangeException>(
            () => services.AddResiliencePolicy("named", Options.Create(options))).ParamName);
        Assert.Equal("timeout", Assert.Throws<ArgumentOutOfRangeException>(
            () => services.AddResiliencePolicy<SampleRequest>(section)).ParamName);
    }

    /// <summary>GIVEN valid registrations and an incomplete named configuration,
    /// THEN registration rejects the incomplete options before modifying the service collection.</summary>
    [Fact]
    public void NamedConfiguration_ShouldRejectIncompleteOptionsAndKeepExistingRegistrations()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["resilience:valid:RetryMaxAttempts"] = "1",
                ["resilience:incomplete:CircuitBreakerFailureThreshold"] = "2",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddResiliencePolicy(new ResilienceOptions { RetryMaxAttempts = 1 });
        services.AddResiliencePolicy("valid", configuration.GetSection("resilience:valid"));
        services.AddResiliencePolicy<SampleRequest>(new ResilienceOptions { RetryMaxAttempts = 1 });
        var registrations = services.ToArray();

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            services.AddResiliencePolicy("incomplete", configuration.GetSection("resilience:incomplete")));

        Assert.Equal("openDuration", exception.ParamName);
        services.Should().Equal(registrations);
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<ResiliencePolicy>().Should().NotBeNull();
        provider.GetRequiredKeyedService<ResiliencePolicy>("valid").Should().NotBeNull();
        provider.GetRequiredKeyedService<ResiliencePolicy>(typeof(SampleRequest)).Should().NotBeNull();
        provider.GetKeyedService<ResiliencePolicy>("incomplete").Should().BeNull();
    }
}
