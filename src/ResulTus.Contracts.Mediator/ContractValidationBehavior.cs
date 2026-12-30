// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using ResulTus.Mediator;
using ResulTus.Validation;

namespace ResulTus.Contracts.Mediator;

/// <summary>
/// Validates requests that have an <see cref="IContractValidator{T}"/> or an
/// <see cref="IContractAsyncValidator{T}"/> registered, short-circuiting the handler with the mapped
/// failure response when validation fails.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
/// <remarks>
/// The open generic behavior is discovered automatically by the ResulTus.Mediator source generator
/// in consumers that reference this package, and it runs outermost (order <c>-1000</c>). Requests
/// without a registered contract validator pass through to the next pipeline step, so generic
/// mediator applications with mixed requests need no per-request behavior wiring. When an
/// asynchronous validator is registered it takes precedence over a synchronous one and receives the
/// pipeline cancellation token. Register a request and its failure mapping with
/// <c>AddContractValidation</c> or one of its overloads.
/// </remarks>
[PipelineBehavior(-1000)]
public sealed class ContractValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly IContractValidator<TRequest>? _validator;
    private readonly IContractAsyncValidator<TRequest>? _asyncValidator;
    private readonly IContractValidationSelector<TRequest, TResponse>? _selector;
    private readonly IContractValidationFailureMapper<TRequest, TResponse>? _mapper;

    /// <summary>
    /// Initializes the behavior from the request's registered validator and failure mapper, when
    /// present.
    /// </summary>
    /// <param name="services">The service provider used to resolve the validator and mapper.</param>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">
    /// A contract validator is registered for <typeparamref name="TRequest"/> but no failure mapper
    /// is registered for <typeparamref name="TResponse"/>.
    /// </exception>
    public ContractValidationBehavior(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _validator = services.GetService<IContractValidator<TRequest>>();
        _asyncValidator = services.GetService<IContractAsyncValidator<TRequest>>();
        if (_validator is null && _asyncValidator is null)
        {
            return;
        }

        _mapper = services.GetService<IContractValidationFailureMapper<TRequest, TResponse>>();
        if (_mapper is null)
        {
            throw new InvalidOperationException(
                $"A contract validator is registered for '{typeof(TRequest).FullName}' but no failure mapper is registered for response '{typeof(TResponse).FullName}'. Register the pair with AddContractValidation, AddContractResultValidation or AddContractTypedResultValidation.");
        }

        _selector = services.GetService<IContractValidationSelector<TRequest, TResponse>>();
    }

    /// <inheritdoc />
    public ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken)
        => _selector is not null && _mapper is not null
            ? HandleSelectedAsync(_selector, _mapper, request, next, cancellationToken)
            : HandleDefault(request, next, cancellationToken);

    private ValueTask<TResponse> HandleDefault(
        TRequest request,
        RequestHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken)
    {
        if (_asyncValidator is not null && _mapper is not null)
        {
            return HandleAsync(_asyncValidator, _mapper, request, next, cancellationToken);
        }

        if (_validator is not null && _mapper is not null)
        {
            var result = _validator.Validate(request);
            if (result.TryGetError(out var errors))
            {
                return new ValueTask<TResponse>(_mapper.Map(RequireIssues(errors)));
            }
        }

        return next(request, cancellationToken);
    }

    private async ValueTask<TResponse> HandleSelectedAsync(
        IContractValidationSelector<TRequest, TResponse> selector,
        IContractValidationFailureMapper<TRequest, TResponse> mapper,
        TRequest request,
        RequestHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await selector.SelectAsync(request, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (selection is null)
        {
            return await HandleDefault(request, next, cancellationToken).ConfigureAwait(false);
        }

        object? winner = (object?)_asyncValidator ?? _validator;
        var result = winner switch
        {
            ContractValidator<TRequest> fluent => await selection.ValidateAsync(fluent, request, cancellationToken).ConfigureAwait(false),
            CompositeContractValidator<TRequest> composite => await composite.ValidateSelectedAsync(request, selection, cancellationToken).ConfigureAwait(false),
            _ => throw new InvalidOperationException("The selected contract validator does not support request validation selection. Use a fluent validator, a selected composite, or return null from the selector."),
        };
        cancellationToken.ThrowIfCancellationRequested();
        if (result.TryGetError(out var errors))
        {
            return mapper.Map(RequireIssues(errors));
        }

        return await next(request, cancellationToken).ConfigureAwait(false);
    }

    private static ValidationErrors RequireIssues(ValidationErrors? errors)
        => errors is { HasErrors: true } ? errors : throw new InvalidOperationException("A failed validation must include at least one issue.");

    private static async ValueTask<TResponse> HandleAsync(
        IContractAsyncValidator<TRequest> validator,
        IContractValidationFailureMapper<TRequest, TResponse> mapper,
        TRequest request,
        RequestHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken).ConfigureAwait(false);
        if (result.TryGetError(out var errors))
        {
            return mapper.Map(RequireIssues(errors));
        }

        return await next(request, cancellationToken).ConfigureAwait(false);
    }
}
