// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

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

    /// <summary>
    /// Registers the default <see cref="ResiliencePolicy"/> singleton configured from
    /// <paramref name="options"/>. Existing registrations are not replaced.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="options">The configuration values to apply.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured value is out of range.</exception>
    public static IServiceCollection AddResiliencePolicy(
        this IServiceCollection services,
        ResilienceOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        services.TryAddSingleton(BuildPolicy(options));
        return services;
    }

    /// <summary>
    /// Registers the default <see cref="ResiliencePolicy"/> singleton configured from
    /// <paramref name="options"/>. Existing registrations are not replaced.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="options">The options carrying the configuration values.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured value is out of range.</exception>
    public static IServiceCollection AddResiliencePolicy(
        this IServiceCollection services,
        IOptions<ResilienceOptions> options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        services.TryAddSingleton(BuildPolicy(options.Value));
        return services;
    }

    /// <summary>
    /// Registers the default <see cref="ResiliencePolicy"/> singleton configured from a
    /// configuration section bound to <see cref="ResilienceOptions"/>. Existing registrations are
    /// not replaced.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="section">The configuration section to bind.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured value is out of range.</exception>
    [RequiresUnreferencedCode("Configuration binding reads ResilienceOptions members by reflection and is not trimming friendly.")]
    [RequiresDynamicCode("Configuration binding may generate dynamic code and is not Native AOT friendly.")]
    public static IServiceCollection AddResiliencePolicy(
        this IServiceCollection services,
        IConfigurationSection section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);

        services.TryAddSingleton(BuildPolicy(BindOptions(section)));
        return services;
    }

    /// <summary>
    /// Registers a named <see cref="ResiliencePolicy"/> keyed singleton configured from
    /// <paramref name="options"/>. Existing registrations for the same name are not replaced.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="name">The policy key; must not be blank.</param>
    /// <param name="options">The configuration values to apply.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured value is out of range.</exception>
    public static IServiceCollection AddResiliencePolicy(
        this IServiceCollection services,
        string name,
        ResilienceOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        var policyName = ValidateName(name);
        ArgumentNullException.ThrowIfNull(options);

        services.TryAddKeyedSingleton<ResiliencePolicy>(policyName, BuildPolicy(options));
        return services;
    }

    /// <summary>
    /// Registers a named <see cref="ResiliencePolicy"/> keyed singleton configured from
    /// <paramref name="options"/>. Existing registrations for the same name are not replaced.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="name">The policy key; must not be blank.</param>
    /// <param name="options">The options carrying the configuration values.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured value is out of range.</exception>
    public static IServiceCollection AddResiliencePolicy(
        this IServiceCollection services,
        string name,
        IOptions<ResilienceOptions> options)
    {
        ArgumentNullException.ThrowIfNull(services);
        var policyName = ValidateName(name);
        ArgumentNullException.ThrowIfNull(options);

        services.TryAddKeyedSingleton<ResiliencePolicy>(policyName, BuildPolicy(options.Value));
        return services;
    }

    /// <summary>
    /// Registers a named <see cref="ResiliencePolicy"/> keyed singleton configured from a
    /// configuration section bound to <see cref="ResilienceOptions"/>. Existing registrations for
    /// the same name are not replaced.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="name">The policy key; must not be blank.</param>
    /// <param name="section">The configuration section to bind.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured value is out of range.</exception>
    [RequiresUnreferencedCode("Configuration binding reads ResilienceOptions members by reflection and is not trimming friendly.")]
    [RequiresDynamicCode("Configuration binding may generate dynamic code and is not Native AOT friendly.")]
    public static IServiceCollection AddResiliencePolicy(
        this IServiceCollection services,
        string name,
        IConfigurationSection section)
    {
        ArgumentNullException.ThrowIfNull(services);
        var policyName = ValidateName(name);
        ArgumentNullException.ThrowIfNull(section);

        services.TryAddKeyedSingleton<ResiliencePolicy>(policyName, BuildPolicy(BindOptions(section)));
        return services;
    }

    /// <summary>
    /// Registers a <see cref="ResiliencePolicy"/> keyed singleton for <typeparamref name="TRequest"/>
    /// so one request type can own its circuit breaker and rate limiter without sharing them with
    /// other requests. Resolve it with
    /// <c>GetRequiredKeyedService&lt;ResiliencePolicy&gt;(typeof(TRequest))</c>.
    /// </summary>
    /// <typeparam name="TRequest">The request type that owns the policy.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="configure">Configures the policy builder.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    public static IServiceCollection AddResiliencePolicy<TRequest>(
        this IServiceCollection services,
        Action<ResiliencePolicyBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var builder = new ResiliencePolicyBuilder();
        configure(builder);
        services.TryAddKeyedSingleton<ResiliencePolicy>(typeof(TRequest), builder.Build());
        return services;
    }

    /// <summary>
    /// Registers a <see cref="ResiliencePolicy"/> keyed singleton for <typeparamref name="TRequest"/>
    /// built lazily by <paramref name="factory"/> when first resolved. Existing registrations for
    /// the same request type are not replaced.
    /// </summary>
    /// <typeparam name="TRequest">The request type that owns the policy.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="factory">Builds the policy from the resolving service provider.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    public static IServiceCollection AddResiliencePolicy<TRequest>(
        this IServiceCollection services,
        Func<IServiceProvider, ResiliencePolicy> factory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);

        services.TryAddKeyedSingleton<ResiliencePolicy>(typeof(TRequest), (provider, _) => factory(provider));
        return services;
    }

    /// <summary>
    /// Registers a <see cref="ResiliencePolicy"/> keyed singleton for <typeparamref name="TRequest"/>
    /// configured from <paramref name="options"/>.
    /// </summary>
    /// <typeparam name="TRequest">The request type that owns the policy.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="options">The configuration values to apply.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured value is out of range.</exception>
    public static IServiceCollection AddResiliencePolicy<TRequest>(
        this IServiceCollection services,
        ResilienceOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        services.TryAddKeyedSingleton<ResiliencePolicy>(typeof(TRequest), BuildPolicy(options));
        return services;
    }

    /// <summary>
    /// Registers a <see cref="ResiliencePolicy"/> keyed singleton for <typeparamref name="TRequest"/>
    /// configured from <paramref name="options"/>.
    /// </summary>
    /// <typeparam name="TRequest">The request type that owns the policy.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="options">The options carrying the configuration values.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured value is out of range.</exception>
    public static IServiceCollection AddResiliencePolicy<TRequest>(
        this IServiceCollection services,
        IOptions<ResilienceOptions> options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        services.TryAddKeyedSingleton<ResiliencePolicy>(typeof(TRequest), BuildPolicy(options.Value));
        return services;
    }

    /// <summary>
    /// Registers a <see cref="ResiliencePolicy"/> keyed singleton for <typeparamref name="TRequest"/>
    /// configured from a configuration section bound to <see cref="ResilienceOptions"/>.
    /// </summary>
    /// <typeparam name="TRequest">The request type that owns the policy.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="section">The configuration section to bind.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured value is out of range.</exception>
    [RequiresUnreferencedCode("Configuration binding reads ResilienceOptions members by reflection and is not trimming friendly.")]
    [RequiresDynamicCode("Configuration binding may generate dynamic code and is not Native AOT friendly.")]
    public static IServiceCollection AddResiliencePolicy<TRequest>(
        this IServiceCollection services,
        IConfigurationSection section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);

        services.TryAddKeyedSingleton<ResiliencePolicy>(typeof(TRequest), BuildPolicy(BindOptions(section)));
        return services;
    }

    /// <summary>
    /// Validates and registers typed named policies as a batch, returning configuration issues
    /// instead of throwing for recognized invalid options. Existing registrations are not replaced.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="policies">The named options; keys must be non-secret policy identifiers.</param>
    /// <returns>The same service collection on success, or the first invalid field of each
    /// invalid policy in input enumeration order on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="policies"/> is null.</exception>
    /// <remarks>
    /// Invalid configuration leaves the service collection unchanged. All supplied options are
    /// validated, including keys already registered; on success the earlier registration wins.
    /// Options must not be changed concurrently during this startup operation. Unexpected
    /// exceptions propagate; only recognized builder option errors are reported. This method
    /// does not bind configuration, resolve services or reload policies.
    /// </remarks>
    public static Result<IServiceCollection, IReadOnlyList<ResiliencePolicyConfigurationIssue>> TryAddNamedResiliencePolicies(
        this IServiceCollection services,
        IReadOnlyDictionary<string, ResilienceOptions> policies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(policies);

        var prepared = new List<(string Name, ResiliencePolicy Policy)>(policies.Count);
        var issues = new List<ResiliencePolicyConfigurationIssue>();
        foreach (var (name, options) in policies)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                issues.Add(new(string.Empty, "Name"));
                continue;
            }

            if (options is null)
            {
                issues.Add(new(name, "Options"));
                continue;
            }

            try
            {
                prepared.Add((name, BuildPolicy(options)));
            }
            catch (ArgumentException exception) when (GetOptionField(exception.ParamName) is { } field)
            {
                issues.Add(new(name, field));
            }
        }

        if (issues.Count > 0)
        {
            return Result<IServiceCollection, IReadOnlyList<ResiliencePolicyConfigurationIssue>>.Failure(issues.AsReadOnly());
        }

        foreach (var (name, policy) in prepared)
        {
            services.TryAddKeyedSingleton<ResiliencePolicy>(name, policy);
        }

        return Result<IServiceCollection, IReadOnlyList<ResiliencePolicyConfigurationIssue>>.Success(services);
    }

    private static string? GetOptionField(string? parameterName)
        => parameterName switch
        {
            "maxAttempts" => nameof(ResilienceOptions.RetryMaxAttempts),
            "baseDelay" => nameof(ResilienceOptions.RetryBaseDelay),
            "backoffFactor" => nameof(ResilienceOptions.RetryBackoffFactor),
            "maxDelay" => nameof(ResilienceOptions.RetryMaxDelay),
            "timeout" => nameof(ResilienceOptions.Timeout),
            "deadline" => nameof(ResilienceOptions.Deadline),
            "failureThreshold" => nameof(ResilienceOptions.CircuitBreakerFailureThreshold),
            "openDuration" => nameof(ResilienceOptions.CircuitBreakerOpenDuration),
            "maxHedgedAttempts" => nameof(ResilienceOptions.HedgeMaxAttempts),
            "hedgeDelay" => nameof(ResilienceOptions.HedgeDelay),
            "permitLimit" => nameof(ResilienceOptions.RateLimitPermitLimit),
            "window" => nameof(ResilienceOptions.RateLimitWindow),
            "queueLimit" => nameof(ResilienceOptions.RateLimitQueueLimit),
            "policyName" => nameof(ResilienceOptions.TelemetryName),
            _ => null,
        };

    private static ResiliencePolicy BuildPolicy(ResilienceOptions options)
        => new ResiliencePolicyBuilder().Configure(options).Build();

    [RequiresUnreferencedCode("Configuration binding reads ResilienceOptions members by reflection and is not trimming friendly.")]
    [RequiresDynamicCode("Configuration binding may generate dynamic code and is not Native AOT friendly.")]
    private static ResilienceOptions BindOptions(IConfigurationSection section)
        => section.Get<ResilienceOptions>() ?? new ResilienceOptions();

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("The policy name is required.", nameof(name));
        }

        return name;
    }
}
