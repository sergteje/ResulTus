// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience;

/// <summary>
/// Describes a retry that is about to run after a transient failure.
/// </summary>
/// <param name="Attempt">The 1-based number of the attempt that just failed.</param>
/// <param name="MaxAttempts">The configured total number of attempts.</param>
/// <param name="Delay">The delay computed before the next attempt.</param>
/// <param name="Error">
/// The failed <see cref="Error"/> for the unit and <see cref="Result{T}"/> tiers, or <c>null</c>
/// for a typed <see cref="Result{TSuccess,TError}"/> execution.
/// </param>
/// <remarks>
/// Typed executions never project their typed error to <see cref="Error"/> just to fill this
/// context, so <see cref="Error"/> is <c>null</c> there.
/// </remarks>
public readonly record struct RetryAttempt(
    int Attempt,
    int MaxAttempts,
    TimeSpan Delay,
    Error? Error = null)
{
    /// <summary>
    /// Gets the 1-based number of the attempt that will run next.
    /// </summary>
    public int NextAttempt => Attempt + 1;
}
