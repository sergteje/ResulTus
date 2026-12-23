// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Resilience.DependencyInjection.Tests;

/// <summary>
/// Tests for registering a policy from a factory that receives the resolving service provider.
/// </summary>
public class ResiliencePolicyFactoryRegistrationTests
{
    /// <summary>
    /// GIVEN a default policy registered by factory
    /// WHEN the provider is built and the policy resolved twice
    /// THEN the factory MUST not run at registration, MUST run once at first resolution with the
    /// provider, MUST resolve a consumer-owned settings service and the policy MUST apply its
    /// configuration.
    /// </summary>
    [Fact]
    public async Task DefaultPolicyFactory_ShouldRunOnceWithTheProvider()
    {
        var settings = new PolicySettings(MaxAttempts: 2, BaseDelay: TimeSpan.Zero);
        var services = new ServiceCollection();
        services.AddSingleton(settings);
        var factoryCalls = 0;
        services.AddResiliencePolicy(provider =>
        {
            factoryCalls++;
            var resolved = provider.GetRequiredService<PolicySettings>();
            return new ResiliencePolicyBuilder()
                .Retry(resolved.MaxAttempts, resolved.BaseDelay)
                .Build();
        });

        using var provider = services.BuildServiceProvider();
        factoryCalls.Should().Be(0);

        var first = provider.GetRequiredService<ResiliencePolicy>();
        var second = provider.GetRequiredService<ResiliencePolicy>();

        factoryCalls.Should().Be(1);
        first.Should().BeSameAs(second);

        var calls = 0;
        var result = await first.ExecuteAsync(_ =>
        {
            calls++;
            return calls == 1
                ? Task.FromResult(Result<int>.Failure(Error.Timeout("T")))
                : Task.FromResult(Result<int>.Success(5));
        }, TestContext.Current.CancellationToken);

        calls.Should().Be(2);
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(5);
    }

    /// <summary>
    /// GIVEN named policies registered by factory
    /// WHEN each keyed policy is resolved
    /// THEN each factory MUST run once with the provider and each key MUST resolve its own
    /// singleton.
    /// </summary>
    [Fact]
    public void NamedPolicyFactory_ShouldResolveIndependentlyByKey()
    {
        var services = new ServiceCollection();
        var mediatorCalls = 0;
        var httpCalls = 0;
        services.AddResiliencePolicy("mediator", provider =>
        {
            mediatorCalls++;
            _ = provider;
            return new ResiliencePolicyBuilder().Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero).Build();
        });
        services.AddResiliencePolicy("http", provider =>
        {
            httpCalls++;
            _ = provider;
            return new ResiliencePolicyBuilder().Timeout(TimeSpan.FromSeconds(1)).Build();
        });

        using var provider = services.BuildServiceProvider();
        mediatorCalls.Should().Be(0);
        httpCalls.Should().Be(0);

        var mediator = provider.GetRequiredKeyedService<ResiliencePolicy>("mediator");
        var mediatorAgain = provider.GetRequiredKeyedService<ResiliencePolicy>("mediator");
        var http = provider.GetRequiredKeyedService<ResiliencePolicy>("http");

        mediator.Should().BeSameAs(mediatorAgain);
        mediator.Should().NotBeSameAs(http);
        mediatorCalls.Should().Be(1);
        httpCalls.Should().Be(1);
    }

    /// <summary>
    /// GIVEN an existing registration
    /// WHEN a factory registration is added for the same service or key
    /// THEN the existing registration MUST win and the factory MUST never run.
    /// </summary>
    [Fact]
    public void ExistingRegistration_ShouldWinAndSuppressTheFactory()
    {
        var existingDefault = new ResiliencePolicyBuilder().Timeout(TimeSpan.FromSeconds(1)).Build();
        var existingNamed = new ResiliencePolicyBuilder().Timeout(TimeSpan.FromSeconds(2)).Build();
        var lateDefaultCalls = 0;
        var lateNamedCalls = 0;
        var services = new ServiceCollection();

        services.AddSingleton(existingDefault);
        services.AddResiliencePolicy(provider =>
        {
            lateDefaultCalls++;
            return new ResiliencePolicyBuilder().Build();
        });
        services.AddResiliencePolicy("shared", existingNamed);
        services.AddResiliencePolicy("shared", provider =>
        {
            lateNamedCalls++;
            return new ResiliencePolicyBuilder().Build();
        });

        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<ResiliencePolicy>().Should().BeSameAs(existingDefault);
        provider.GetRequiredKeyedService<ResiliencePolicy>("shared").Should().BeSameAs(existingNamed);
        lateDefaultCalls.Should().Be(0);
        lateNamedCalls.Should().Be(0);

        // Two factory registrations for the same key: the first wins and the second never runs.
        var firstCalls = 0;
        var secondCalls = 0;
        var twoFactories = new ServiceCollection();
        twoFactories.AddResiliencePolicy("shared", provider =>
        {
            firstCalls++;
            return new ResiliencePolicyBuilder().Timeout(TimeSpan.FromSeconds(3)).Build();
        });
        twoFactories.AddResiliencePolicy("shared", provider =>
        {
            secondCalls++;
            return new ResiliencePolicyBuilder().Timeout(TimeSpan.FromSeconds(4)).Build();
        });

        using var twoProviders = twoFactories.BuildServiceProvider();
        _ = twoProviders.GetRequiredKeyedService<ResiliencePolicy>("shared");
        firstCalls.Should().Be(1);
        secondCalls.Should().Be(0);
    }

    /// <summary>
    /// GIVEN null or blank arguments
    /// WHEN the factory overloads are called
    /// THEN each MUST throw with the documented exception and parameter name.
    /// </summary>
    [Fact]
    public void FactoryRegistration_ShouldRejectInvalidArguments()
    {
        IServiceCollection services = new ServiceCollection();
        Func<IServiceProvider, ResiliencePolicy> factory = _ => new ResiliencePolicyBuilder().Build();

        FluentActions.Invoking(() => ResilienceServiceCollectionExtensions.AddResiliencePolicy(
                null!, factory))
            .Should().Throw<ArgumentNullException>().WithParameterName("services");
        FluentActions.Invoking(() => services.AddResiliencePolicy(
                (Func<IServiceProvider, ResiliencePolicy>)null!))
            .Should().Throw<ArgumentNullException>().WithParameterName("factory");
        FluentActions.Invoking(() => ResilienceServiceCollectionExtensions.AddResiliencePolicy(
                null!, "name", factory))
            .Should().Throw<ArgumentNullException>().WithParameterName("services");
        FluentActions.Invoking(() => services.AddResiliencePolicy(
                " ", factory))
            .Should().Throw<ArgumentException>().WithParameterName("name");
        FluentActions.Invoking(() => services.AddResiliencePolicy(
                (string)null!, factory))
            .Should().Throw<ArgumentException>().WithParameterName("name");
        FluentActions.Invoking(() => services.AddResiliencePolicy(
                "name", (Func<IServiceProvider, ResiliencePolicy>)null!))
            .Should().Throw<ArgumentNullException>().WithParameterName("factory");
    }

    /// <summary>
    /// GIVEN either factory registration
    /// WHEN chained
    /// THEN it MUST return the same service collection.
    /// </summary>
    [Fact]
    public void FactoryRegistration_ShouldReturnTheSameServiceCollection()
    {
        var services = new ServiceCollection();
        Func<IServiceProvider, ResiliencePolicy> factory = _ => new ResiliencePolicyBuilder().Build();

        services.AddResiliencePolicy(factory).Should().BeSameAs(services);
        services.AddResiliencePolicy("a", factory).Should().BeSameAs(services);
    }

    private sealed record PolicySettings(int MaxAttempts, TimeSpan BaseDelay);
}
