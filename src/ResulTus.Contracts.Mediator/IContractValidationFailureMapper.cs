// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Validation;

namespace ResulTus.Contracts.Mediator;

/// <summary>
/// Maps the validation failures of <typeparamref name="TRequest"/> to its mediator response type
/// <typeparamref name="TResponse"/>.
/// </summary>
/// <typeparam name="TRequest">The request type being validated.</typeparam>
/// <typeparam name="TResponse">The response type produced by the request handler.</typeparam>
public interface IContractValidationFailureMapper<TRequest, TResponse>
{
    /// <summary>Builds the failed response from the collected validation errors.</summary>
    /// <param name="errors">The validation failures reported by the contract validator.</param>
    /// <returns>The response the behavior returns without calling the handler.</returns>
    TResponse Map(ValidationErrors errors);
}
