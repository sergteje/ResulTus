// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics.CodeAnalysis;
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

    /// <summary>
    /// Registers an asynchronous <paramref name="validator"/> and a failure mapper that builds the
    /// response with <paramref name="failureFactory"/>.
    /// </summary>
    /// <typeparam name="TRequest">The request type being validated.</typeparam>
    /// <typeparam name="TResponse">The response type produced by the request handler.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="validator">The generated asynchronous contract validator for the request type.</param>
    /// <param name="failureFactory">Builds the failed response from the collected validation errors.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    public static IServiceCollection AddContractValidation<TRequest, TResponse>(
        this IServiceCollection services,
        IContractAsyncValidator<TRequest> validator,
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
    /// Registers an asynchronous <paramref name="validator"/> for a request whose response is
    /// <see cref="Result{T}"/>, mapping failures to a <see cref="ErrorType.Validation"/> error whose
    /// message states the failure count.
    /// </summary>
    /// <typeparam name="TRequest">The request type being validated.</typeparam>
    /// <typeparam name="TSuccess">The response payload type.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="validator">The generated asynchronous contract validator for the request type.</param>
    /// <param name="errorCode">The error code carried by the failed response; defaults to <c>Validation.Failed</c>.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    public static IServiceCollection AddContractResultValidation<TRequest, TSuccess>(
        this IServiceCollection services,
        IContractAsyncValidator<TRequest> validator,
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
    /// Registers an asynchronous <paramref name="validator"/> for a request whose response is
    /// <see cref="Result{TSuccess, TError}"/> with <see cref="Validation.ValidationErrors"/> as the
    /// error type, preserving every collected issue.
    /// </summary>
    /// <typeparam name="TRequest">The request type being validated.</typeparam>
    /// <typeparam name="TSuccess">The response payload type.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="validator">The generated asynchronous contract validator for the request type.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    public static IServiceCollection AddContractTypedResultValidation<TRequest, TSuccess>(
        this IServiceCollection services,
        IContractAsyncValidator<TRequest> validator)
        where TRequest : IRequest<Result<TSuccess, Validation.ValidationErrors>>
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(validator);

        return services.AddContractValidation<TRequest, Result<TSuccess, Validation.ValidationErrors>>(
            validator,
            errors => Result<TSuccess, Validation.ValidationErrors>.Failure(errors));
    }

    /// <summary>
    /// Registers <paramref name="validator"/> for a request whose response is
    /// <see cref="Result{TSuccess, TError}"/>, mapping validation failures through the consumer's
    /// <paramref name="errorFactory"/> so application-owned error types (such as a request error
    /// carrying validation errors) need no per-request mapper.
    /// </summary>
    /// <typeparam name="TRequest">The request type being validated.</typeparam>
    /// <typeparam name="TSuccess">The response payload type.</typeparam>
    /// <typeparam name="TError">The application-owned error type.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="validator">The generated contract validator for the request type.</param>
    /// <param name="errorFactory">Builds the typed error from the collected validation errors.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    public static IServiceCollection AddContractTypedResultValidation<TRequest, TSuccess, TError>(
        this IServiceCollection services,
        IContractValidator<TRequest> validator,
        Func<Validation.ValidationErrors, TError> errorFactory)
        where TRequest : IRequest<Result<TSuccess, TError>>
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(errorFactory);

        return services.AddContractValidation<TRequest, Result<TSuccess, TError>>(
            validator,
            errors => Result<TSuccess, TError>.Failure(errorFactory(errors)));
    }

    /// <summary>
    /// Registers an asynchronous <paramref name="validator"/> for a request whose response is
    /// <see cref="Result{TSuccess, TError}"/>, mapping validation failures through the consumer's
    /// <paramref name="errorFactory"/>.
    /// </summary>
    /// <typeparam name="TRequest">The request type being validated.</typeparam>
    /// <typeparam name="TSuccess">The response payload type.</typeparam>
    /// <typeparam name="TError">The application-owned error type.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="validator">The generated asynchronous contract validator for the request type.</param>
    /// <param name="errorFactory">Builds the typed error from the collected validation errors.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    public static IServiceCollection AddContractTypedResultValidation<TRequest, TSuccess, TError>(
        this IServiceCollection services,
        IContractAsyncValidator<TRequest> validator,
        Func<Validation.ValidationErrors, TError> errorFactory)
        where TRequest : IRequest<Result<TSuccess, TError>>
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(errorFactory);

        return services.AddContractValidation<TRequest, Result<TSuccess, TError>>(
            validator,
            errors => Result<TSuccess, TError>.Failure(errorFactory(errors)));
    }

    /// <summary>
    /// Registers a generated contract validator type through dependency injection together with a
    /// failure mapper that builds the response with <paramref name="failureFactory"/>. Use this
    /// overload when the validator needs services injected into its constructor (for example rules
    /// marked with <see cref="ContractRuleAttribute.Inject"/>).
    /// </summary>
    /// <typeparam name="TRequest">The request type being validated.</typeparam>
    /// <typeparam name="TResponse">The response type produced by the request handler.</typeparam>
    /// <typeparam name="TValidator">The generated validator type for the request.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="failureFactory">Builds the failed response from the collected validation errors.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">
    /// <typeparamref name="TValidator"/> implements neither <see cref="IContractValidator{T}"/> nor
    /// <see cref="IContractAsyncValidator{T}"/> for <typeparamref name="TRequest"/>.
    /// </exception>
    public static IServiceCollection AddContractValidation<
        TRequest,
        TResponse,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TValidator>(
        this IServiceCollection services,
        Func<Validation.ValidationErrors, TResponse> failureFactory)
        where TValidator : class
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(failureFactory);

        services.TryAddSingleton<TValidator>();
        RegisterValidatorInterfaces<TRequest, TValidator>(services);
        services.TryAddSingleton<IContractValidationFailureMapper<TRequest, TResponse>>(
            new DelegateContractValidationFailureMapper<TRequest, TResponse>(failureFactory));

        return services;
    }

    /// <summary>
    /// Registers a generated contract validator type through dependency injection for a request
    /// whose response is <see cref="Result{TSuccess, TError}"/>, mapping validation failures through
    /// the consumer's <paramref name="errorFactory"/>.
    /// </summary>
    /// <typeparam name="TRequest">The request type being validated.</typeparam>
    /// <typeparam name="TSuccess">The response payload type.</typeparam>
    /// <typeparam name="TError">The application-owned error type.</typeparam>
    /// <typeparam name="TValidator">The generated validator type for the request.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="errorFactory">Builds the typed error from the collected validation errors.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">
    /// <typeparamref name="TValidator"/> implements neither <see cref="IContractValidator{T}"/> nor
    /// <see cref="IContractAsyncValidator{T}"/> for <typeparamref name="TRequest"/>.
    /// </exception>
    public static IServiceCollection AddContractTypedResultValidation<
        TRequest,
        TSuccess,
        TError,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TValidator>(
        this IServiceCollection services,
        Func<Validation.ValidationErrors, TError> errorFactory)
        where TRequest : IRequest<Result<TSuccess, TError>>
        where TValidator : class
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(errorFactory);

        services.TryAddSingleton<TValidator>();
        RegisterValidatorInterfaces<TRequest, TValidator>(services);
        services.TryAddSingleton<IContractValidationFailureMapper<TRequest, Result<TSuccess, TError>>>(
            new DelegateContractValidationFailureMapper<TRequest, Result<TSuccess, TError>>(
                errors => Result<TSuccess, TError>.Failure(errorFactory(errors))));

        return services;
    }

    private static void RegisterValidatorInterfaces<TRequest, TValidator>(IServiceCollection services)
        where TValidator : class
    {
        var validatorType = typeof(TValidator);
        var registered = false;

        if (typeof(IContractValidator<TRequest>).IsAssignableFrom(validatorType))
        {
            services.TryAddSingleton<IContractValidator<TRequest>>(
                provider => (IContractValidator<TRequest>)(object)provider.GetRequiredService<TValidator>());
            registered = true;
        }

        if (typeof(IContractAsyncValidator<TRequest>).IsAssignableFrom(validatorType))
        {
            services.TryAddSingleton<IContractAsyncValidator<TRequest>>(
                provider => (IContractAsyncValidator<TRequest>)(object)provider.GetRequiredService<TValidator>());
            registered = true;
        }

        if (!registered)
        {
            throw new InvalidOperationException(
                $"The validator type '{validatorType.FullName}' must implement IContractValidator<{typeof(TRequest).FullName}> or IContractAsyncValidator<{typeof(TRequest).FullName}>.");
        }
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
