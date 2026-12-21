// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Validation;

namespace ResulTus.Contracts;

/// <summary>
/// Validates a contract type and returns the typed result: the instance on success, or the
/// collected <see cref="ValidationErrors"/> on failure.
/// </summary>
/// <typeparam name="T">The contract type.</typeparam>
public interface IContractValidator<T>
{
    /// <summary>Validates <paramref name="instance"/>.</summary>
    /// <param name="instance">The instance to validate.</param>
    /// <returns>A successful result carrying the instance, or a failure carrying every issue.</returns>
    Result<T, ValidationErrors> Validate(T instance);
}
