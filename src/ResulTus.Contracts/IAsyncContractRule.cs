// Copyright (c) ResulTus. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Contracts;

/// <summary>
/// A custom property rule invoked asynchronously by a generated contract async validator.
/// </summary>
/// <typeparam name="T">The property type the rule validates.</typeparam>
public interface IAsyncContractRule<in T>
{
    /// <summary>
    /// Validates <paramref name="value"/>.
    /// </summary>
    /// <param name="value">The property value to validate.</param>
    /// <param name="cancellationToken">The cancellation token supplied by the caller.</param>
    /// <returns>
    /// A valid outcome, or an invalid outcome carrying the failure message; a <c>null</c> message
    /// falls back to the attribute message.
    /// </returns>
    ValueTask<ContractRuleOutcome> TryValidateAsync(T value, CancellationToken cancellationToken);
}
