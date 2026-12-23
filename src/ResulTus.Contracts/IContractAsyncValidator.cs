// Copyright (c) ResulTus. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using ResulTus.Validation;

namespace ResulTus.Contracts;

/// <summary>
/// Validates a contract type asynchronously, returning the typed result: the instance on success,
/// or the collected <see cref="ValidationErrors"/> on failure.
/// </summary>
/// <remarks>
/// A generated validator implements this interface instead of <see cref="IContractValidator{T}"/>
/// when the contract declares at least one asynchronous rule; it runs every synchronous built-in
/// rule together with every custom rule and honors the caller's cancellation token.
/// </remarks>
/// <typeparam name="T">The contract type.</typeparam>
public interface IContractAsyncValidator<T>
{
    /// <summary>
    /// Validates <paramref name="instance"/>.
    /// </summary>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="cancellationToken">The cancellation token supplied by the caller.</param>
    /// <returns>A successful result carrying the instance, or a failure carrying every issue.</returns>
    ValueTask<Result<T, ValidationErrors>> ValidateAsync(T instance, CancellationToken cancellationToken);
}
