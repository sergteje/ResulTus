// Copyright (c) ResulTus. All rights reserved.

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace ResulTus.AspNetCore;

/// <summary>Opt-in global and endpoint status mappings for the existing Result adapters.</summary>
/// <remarks>
/// The contextual selector checks the endpoint policy, then the application's registered policy,
/// then the existing default. Code rules precede type rules within each policy. Direct adapters
/// with an explicitly supplied selector remain in control. Status mapping is independent of
/// <see cref="ResultProblemDetailsPolicyExtensions"/>, which callers opt into separately.
/// </remarks>
public static class ResultHttpPolicyExtensions
{
    /// <summary>Registers a single immutable application-wide HTTP status policy.</summary>
    /// <param name="services">The application's service collection.</param>
    /// <param name="policy">The immutable policy.</param>
    /// <returns>The same service collection.</returns>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="InvalidOperationException">A policy has already been registered.</exception>
    public static IServiceCollection AddResultHttpPolicy(this IServiceCollection services, ResultHttpPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(policy);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(ResultHttpPolicy)))
        {
            throw new InvalidOperationException("An application Result HTTP policy is already registered.");
        }

        return services.AddSingleton(policy);
    }

    /// <summary>Attaches a policy to an endpoint convention builder.</summary>
    /// <typeparam name="TBuilder">The concrete ASP.NET Core convention builder.</typeparam>
    /// <param name="builder">The endpoint or group of endpoints being configured.</param>
    /// <param name="policy">The immutable policy.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <remarks>
    /// When conventions contribute multiple policy metadata entries, ASP.NET Core's most
    /// significant (last) entry is the endpoint policy; they are not merged.
    /// </remarks>
    public static TBuilder WithResultHttpPolicy<TBuilder>(this TBuilder builder, ResultHttpPolicy policy)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(policy);
        builder.Add(endpoint => endpoint.Metadata.Add(policy));
        return builder;
    }

    /// <summary>Gets the contextual selector to pass to an existing Result HTTP or MVC adapter.</summary>
    /// <param name="context">The current request context.</param>
    /// <returns>A selector using the endpoint, global and default mapping precedence.</returns>
    /// <exception cref="ArgumentNullException">The context is null.</exception>
    public static Func<Error, int> GetResultStatusSelector(this HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var endpoint = context.GetEndpoint()?.Metadata.GetMetadata<ResultHttpPolicy>();
        var global = context.RequestServices?.GetService<ResultHttpPolicy>();
        if (endpoint is null && global is null)
        {
            return ResultHttpStatus.GetStatusCode;
        }

        return error => ResolveStatusCode(error.Code, error.Type, endpoint, global);
    }

    // Metadata declarations and live conversions share exactly the same code/type precedence.
    internal static int ResolveStatusCode(string code, ErrorType type, ResultHttpPolicy? endpoint,
        ResultHttpPolicy? global)
    {
        if (endpoint is not null && endpoint.TryGetStatusCode(code, type, out var status))
        {
            return status;
        }

        return global is not null && global.TryGetStatusCode(code, type, out status)
            ? status
            : ResultHttpStatus.GetStatusCode(type);
    }
}
