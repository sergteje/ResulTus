// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>
/// A custom property rule invoked by a generated contract validator.
/// </summary>
/// <typeparam name="T">The property type the rule validates.</typeparam>
public interface IContractRule<in T>
{
    /// <summary>Validates <paramref name="value"/>.</summary>
    /// <param name="value">The property value to validate.</param>
    /// <param name="errorMessage">The failure message when invalid; <c>null</c> uses the attribute fallback.</param>
    /// <returns><c>true</c> when the value is valid; otherwise <c>false</c>.</returns>
    bool TryValidate(T value, out string? errorMessage);
}
