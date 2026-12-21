// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ResulTus.Mediator;

namespace ResulTus.Contracts.Mediator;

/// <summary>
/// Registration helpers that pair a generated contract validator with the failure mapping the
/// <see cref="ContractValidationBehavior{TRequest, TResponse}"/> returns when validation fails.
/// </summary>
public static class ContractValidationServiceCollectionExtensions
{
    /// <summary>
    /// Registers <paramref name="validator"/> and a failure mapper that builds the response with
    /// <paramref name="failureFactory"/>.
    /// </summary>
    /// <typeparam name="TRequest">The request type being validated.</typeparam>
    /// <typeparam name="TResponse">The response type produced by the request handler.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="validator">The generated contract validator for the request type.</param>
    /// <param name="failureFactory">Builds the failed response from the collected validation errors.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    public static IServiceCollection AddContractValidation<TRequest, TResponse>(
        this IServiceCollection services,
        IContractValidator<TRequest> validator,
        Func<Validation.ValidationErrors, TResponse> failureFactory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(failureFactory);

        services.TryAddSingleton(validator);
        services.TryAddSingleton<IContractValidationFailureMapper<TRequest, TResponse>>(
            new DelegateContractValidationFailureMapper<TRequest, TResponse>(failureFactory));

        return services;
    }

    /// <summary>
    /// Registers <paramref name="validator"/> for a request whose response is
    /// <see cref="Result{T}"/>, mapping failures to a <see cref="ErrorType.Validation"/> error whose
    /// message states the failure count.
    /// </summary>
    /// <typeparam name="TRequest">The request type being validated.</typeparam>
    /// <typeparam name="TSuccess">The response payload type.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="validator">The generated contract validator for the request type.</param>
    /// <param name="errorCode">The error code carried by the failed response; defaults to <c>Validation.Failed</c>.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    public static IServiceCollection AddContractResultValidation<TRequest, TSuccess>(
        this IServiceCollection services,
        IContractValidator<TRequest> validator,
        string errorCode = "Validation.Failed")
        where TRequest : IRequest<Result<TSuccess>>
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(errorCode);

        return services.AddContractValidation<TRequest, Result<TSuccess>>(
            validator,
            errors => Result<TSuccess>.Failure(errors.ToError(errorCode)));
    }

    /// <summary>
    /// Registers <paramref name="validator"/> for a request whose response is
    /// <see cref="Result{TSuccess, TError}"/> with <see cref="Validation.ValidationErrors"/> as the
    /// error type, preserving every collected issue.
    /// </summary>
    /// <typeparam name="TRequest">The request type being validated.</typeparam>
    /// <typeparam name="TSuccess">The response payload type.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="validator">The generated contract validator for the request type.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    public static IServiceCollection AddContractTypedResultValidation<TRequest, TSuccess>(
        this IServiceCollection services,
        IContractValidator<TRequest> validator)
        where TRequest : IRequest<Result<TSuccess, Validation.ValidationErrors>>
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(validator);

        return services.AddContractValidation<TRequest, Result<TSuccess, Validation.ValidationErrors>>(
            validator,
            errors => Result<TSuccess, Validation.ValidationErrors>.Failure(errors));
    }
}

/// <summary>Adapts a failure factory delegate to <see cref="IContractValidationFailureMapper{TRequest, TResponse}"/>.</summary>
internal sealed class DelegateContractValidationFailureMapper<TRequest, TResponse>
    : IContractValidationFailureMapper<TRequest, TResponse>
{
    private readonly Func<Validation.ValidationErrors, TResponse> _failureFactory;

    internal DelegateContractValidationFailureMapper(Func<Validation.ValidationErrors, TResponse> failureFactory)
        => _failureFactory = failureFactory;

    public TResponse Map(Validation.ValidationErrors errors) => _failureFactory(errors);
}
