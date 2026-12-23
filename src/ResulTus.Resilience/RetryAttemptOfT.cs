// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience;

/// <summary>
/// Describes a retry that is about to run for a typed <see cref="Result{TSuccess,TError}"/>
/// execution, carrying the failed typed error.
/// </summary>
/// <typeparam name="TError">The typed error's type.</typeparam>
/// <param name="Attempt">The 1-based number of the attempt that just failed.</param>
/// <param name="MaxAttempts">The configured total number of attempts.</param>
/// <param name="Delay">The delay computed before the next attempt.</param>
/// <param name="Error">The typed error the failed attempt returned.</param>
public readonly record struct RetryAttempt<TError>(
    int Attempt,
    int MaxAttempts,
    TimeSpan Delay,
    TError Error)
{
    /// <summary>
    /// Gets the 1-based number of the attempt that will run next.
    /// </summary>
    public int NextAttempt => Attempt + 1;
}
