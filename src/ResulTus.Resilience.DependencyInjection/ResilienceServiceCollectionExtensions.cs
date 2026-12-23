// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ResulTus.Resilience.DependencyInjection;

/// <summary>
/// Registers resilience policies in a service collection so application services can receive them
/// from DI instead of rebuilding them. Only the dependency-injection abstractions are referenced;
/// no Polly or Microsoft.Extensions.Resilience dependency is added.
/// </summary>
public static class ResilienceServiceCollectionExtensions
{
    /// <summary>
    /// Registers the default <see cref="ResiliencePolicy"/> singleton built by
    /// <paramref name="configure"/>. Existing registrations are not replaced.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="configure">Configures the policy builder.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    public static IServiceCollection AddResiliencePolicy(
        this IServiceCollection services,
        Action<ResiliencePolicyBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var builder = new ResiliencePolicyBuilder();
        configure(builder);
        services.TryAddSingleton(builder.Build());
        return services;
    }

    /// <summary>
    /// Registers the default <see cref="ResiliencePolicy"/> singleton built by
    /// <paramref name="factory"/> when the policy is first resolved. Existing registrations are not
    /// replaced and <paramref name="factory"/> is not invoked.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="factory">Builds the policy from the resolving service provider.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="factory"/> is <c>null</c>.</exception>
    /// <remarks>
    /// The factory runs once, when the singleton is first resolved, and receives the service
    /// provider so the caller can resolve its own options or settings without this package
    /// referencing a configuration or options abstraction.
    /// </remarks>
    public static IServiceCollection AddResiliencePolicy(
        this IServiceCollection services,
        Func<IServiceProvider, ResiliencePolicy> factory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);

        services.TryAddSingleton<ResiliencePolicy>(factory);
        return services;
    }

    /// <summary>
    /// Registers a named <see cref="ResiliencePolicy"/> keyed singleton built by
    /// <paramref name="configure"/>. Resolve it with
    /// <c>GetRequiredKeyedService&lt;ResiliencePolicy&gt;(name)</c>.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="name">The policy key; must not be blank.</param>
    /// <param name="configure">Configures the policy builder.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="configure"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or whitespace.</exception>
    public static IServiceCollection AddResiliencePolicy(
        this IServiceCollection services,
        string name,
        Action<ResiliencePolicyBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        var policyName = ValidateName(name);
        ArgumentNullException.ThrowIfNull(configure);

        var builder = new ResiliencePolicyBuilder();
        configure(builder);
        services.TryAddKeyedSingleton<ResiliencePolicy>(policyName, builder.Build());
        return services;
    }

    /// <summary>
    /// Registers a named <see cref="ResiliencePolicy"/> keyed singleton built by
    /// <paramref name="factory"/> when the policy is first resolved. Existing registrations for the
    /// same name are not replaced and <paramref name="factory"/> is not invoked.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="name">The policy key; must not be blank.</param>
    /// <param name="factory">Builds the policy from the resolving service provider.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="factory"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or whitespace.</exception>
    /// <remarks>
    /// The factory runs once per key, when the singleton is first resolved, and receives the
    /// service provider so the caller can resolve its own options or settings without this package
    /// referencing a configuration or options abstraction.
    /// </remarks>
    public static IServiceCollection AddResiliencePolicy(
        this IServiceCollection services,
        string name,
        Func<IServiceProvider, ResiliencePolicy> factory)
    {
        ArgumentNullException.ThrowIfNull(services);
        var policyName = ValidateName(name);
        ArgumentNullException.ThrowIfNull(factory);

        services.TryAddKeyedSingleton<ResiliencePolicy>(policyName, (provider, _) => factory(provider));
        return services;
    }

    /// <summary>
    /// Registers an existing <see cref="ResiliencePolicy"/> as a named keyed singleton. Existing
    /// registrations for the same name are not replaced.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="name">The policy key; must not be blank.</param>
    /// <param name="policy">The policy instance to register.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="policy"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or whitespace.</exception>
    public static IServiceCollection AddResiliencePolicy(
        this IServiceCollection services,
        string name,
        ResiliencePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(services);
        var policyName = ValidateName(name);
        ArgumentNullException.ThrowIfNull(policy);

        services.TryAddKeyedSingleton<ResiliencePolicy>(policyName, policy);
        return services;
    }

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("The policy name is required.", nameof(name));
        }

        return name;
    }
}
