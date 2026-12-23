// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>
/// The outcome of an asynchronous contract rule: whether the value is valid and, when it is not,
/// the message to report.
/// </summary>
/// <param name="IsValid"><c>true</c> when the value satisfies the rule.</param>
/// <param name="ErrorMessage">The failure message when invalid, or <c>null</c> to use the attribute fallback.</param>
public readonly record struct ContractRuleOutcome(bool IsValid, string? ErrorMessage)
{
    /// <summary>
    /// Gets a valid outcome.
    /// </summary>
    public static ContractRuleOutcome Valid => new(true, null);

    /// <summary>
    /// Creates an invalid outcome.
    /// </summary>
    /// <param name="errorMessage">The failure message, or <c>null</c> to use the attribute fallback.</param>
    /// <returns>The invalid outcome.</returns>
    public static ContractRuleOutcome Invalid(string? errorMessage = null) => new(false, errorMessage);
}
