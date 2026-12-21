// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Resilience.DependencyInjection.Tests;

/// <summary>Policy registration and resolution through dependency injection.</summary>
public class ResilienceServiceCollectionExtensionsTests
{
    /// <summary>GIVEN a default policy WHEN registered THEN the same singleton is resolved and configured.</summary>
    [Fact]
    public async Task DefaultPolicy_ShouldBeRegisteredAsSingletonWithConfiguration()
    {
        var services = new ServiceCollection();
        services.AddResiliencePolicy(builder => builder.Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero));

        using var provider = services.BuildServiceProvider();
        var first = provider.GetRequiredService<ResiliencePolicy>();
        var second = provider.GetRequiredService<ResiliencePolicy>();

        first.Should().BeSameAs(second);

        var calls = 0;
        var result = await first.ExecuteAsync(async token =>
        {
            calls++;
            await Task.Yield();
            return calls == 1
                ? Result<int>.Failure(Error.Timeout("T"))
                : Result<int>.Success(5);
        }, TestContext.Current.CancellationToken);

        calls.Should().Be(2);
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(5);
    }

    /// <summary>GIVEN named policies WHEN registered THEN each keyed singleton resolves independently.</summary>
    [Fact]
    public void NamedPolicies_ShouldResolveAsKeyedSingletons()
    {
        var services = new ServiceCollection();
        services.AddResiliencePolicy("http", builder => builder.Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero));
        services.AddResiliencePolicy("db", builder => builder.Timeout(TimeSpan.FromSeconds(1)));

        using var provider = services.BuildServiceProvider();
        var http = provider.GetRequiredKeyedService<ResiliencePolicy>("http");
        var httpAgain = provider.GetRequiredKeyedService<ResiliencePolicy>("http");
        var database = provider.GetRequiredKeyedService<ResiliencePolicy>("db");

        http.Should().BeSameAs(httpAgain);
        http.Should().NotBeSameAs(database);
    }

    /// <summary>GIVEN an existing policy WHEN registered by instance THEN the same instance resolves.</summary>
    [Fact]
    public void InstanceOverload_ShouldRegisterTheProvidedPolicy()
    {
        var policy = new ResiliencePolicyBuilder().Timeout(TimeSpan.FromSeconds(2)).Build();
        var services = new ServiceCollection();
        services.AddResiliencePolicy("shared", policy);

        using var provider = services.BuildServiceProvider();

        provider.GetRequiredKeyedService<ResiliencePolicy>("shared").Should().BeSameAs(policy);
    }

    /// <summary>GIVEN repeated registrations WHEN resolved THEN the first policy wins.</summary>
    [Fact]
    public void RepeatedRegistrations_ShouldKeepTheFirstPolicy()
    {
        var first = new ResiliencePolicyBuilder().Timeout(TimeSpan.FromSeconds(1)).Build();
        var second = new ResiliencePolicyBuilder().Timeout(TimeSpan.FromSeconds(5)).Build();
        var firstDefault = new ResiliencePolicyBuilder().Build();
        var services = new ServiceCollection();

        services.AddResiliencePolicy("shared", first);
        services.AddResiliencePolicy("shared", second);
        services.AddResiliencePolicy("shared", builder => builder.Timeout(TimeSpan.FromSeconds(9)));
        services.AddSingleton(firstDefault);
        services.AddResiliencePolicy(builder => builder.Timeout(TimeSpan.FromSeconds(9)));
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredKeyedService<ResiliencePolicy>("shared").Should().BeSameAs(first);
        provider.GetRequiredService<ResiliencePolicy>().Should().BeSameAs(firstDefault);
    }

    /// <summary>GIVEN null or blank arguments WHEN registering THEN each helper rejects them.</summary>
    [Fact]
    public void Registration_ShouldRejectInvalidArguments()
    {
        IServiceCollection services = new ServiceCollection();
        var policy = new ResiliencePolicyBuilder().Build();

        FluentActions.Invoking(() => ResilienceServiceCollectionExtensions.AddResiliencePolicy(
                null!, _ => { }))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy((Action<ResiliencePolicyBuilder>)null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => ResilienceServiceCollectionExtensions.AddResiliencePolicy(
                null!, "name", _ => { }))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy("name", (Action<ResiliencePolicyBuilder>)null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy(" ", _ => { }))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy((string)null!, _ => { }))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => ResilienceServiceCollectionExtensions.AddResiliencePolicy(
                null!, "name", policy))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy("name", (ResiliencePolicy)null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy(" ", policy))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => services.AddResiliencePolicy((string)null!, policy))
            .Should().Throw<ArgumentException>();
    }

    /// <summary>GIVEN a registration WHEN chained THEN the same service collection is returned.</summary>
    [Fact]
    public void Registration_ShouldReturnTheSameServiceCollection()
    {
        var services = new ServiceCollection();
        var policy = new ResiliencePolicyBuilder().Build();

        services.AddResiliencePolicy(_ => { }).Should().BeSameAs(services);
        services.AddResiliencePolicy("a", _ => { }).Should().BeSameAs(services);
        services.AddResiliencePolicy("b", policy).Should().BeSameAs(services);
    }
}
