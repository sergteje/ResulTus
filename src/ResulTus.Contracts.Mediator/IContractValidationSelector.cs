// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts.Mediator;

/// <summary>Selects the validation options for one request in its mediator service scope.</summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
/// <remarks>Register this optional service with the appropriate lifetime. Cancellation and exceptions propagate.</remarks>
public interface IContractValidationSelector<TRequest, TResponse>
{
    /// <summary>Returns the selection, or null to use the registered validator's ordinary behavior.</summary>
    /// <param name="request">The original request.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    ValueTask<ContractValidationSelection<TRequest>?> SelectAsync(TRequest request, CancellationToken cancellationToken);
}
