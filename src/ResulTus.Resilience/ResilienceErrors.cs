// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience;

/// <summary>
/// Errors produced by resilience policies and the default transient classifier.
/// </summary>
public static class ResilienceErrors
{
    /// <summary>The error code of a per-attempt timeout produced by a resilience policy.</summary>
    public const string TimeoutCode = "Resilience.Timeout";

    /// <summary>The error code when the total execution deadline elapses.</summary>
    public const string DeadlineExceededCode = "Resilience.DeadlineExceeded";

    /// <summary>The error code of a fail-fast response while a circuit is open.</summary>
    public const string CircuitOpenCode = "Resilience.CircuitOpen";

    /// <summary>The error code of a fail-fast response when the rate limiter queue is full.</summary>
    public const string RateLimitedCode = "Resilience.RateLimited";

    /// <summary>
    /// Creates the error reported when an attempt exceeds the policy timeout.
    /// </summary>
    /// <returns>A <see cref="ErrorType.Timeout"/> error with code <see cref="TimeoutCode"/>.</returns>
    public static Error Timeout() => Error.Timeout(TimeoutCode, "The operation timed out.");

    /// <summary>
    /// Creates the terminal error reported when the total operation deadline elapses.
    /// </summary>
    /// <returns>A <see cref="ErrorType.Timeout"/> error with code <see cref="DeadlineExceededCode"/>.</returns>
    public static Error DeadlineExceeded() => Error.Timeout(DeadlineExceededCode, "The operation deadline was exceeded.");

    /// <summary>
    /// Creates the error returned without invoking the operation while the circuit is open.
    /// </summary>
    /// <returns>A <see cref="ErrorType.Failure"/> error with code <see cref="CircuitOpenCode"/>.</returns>
    public static Error CircuitOpen() => Error.Failure(CircuitOpenCode, "The circuit is open.");

    /// <summary>
    /// Creates the error returned without invoking the operation when the rate limiter queue is full.
    /// </summary>
    /// <returns>A <see cref="ErrorType.Failure"/> error with code <see cref="RateLimitedCode"/>.</returns>
    public static Error RateLimited() => Error.Failure(RateLimitedCode, "The rate limit was exceeded.");

    /// <summary>
    /// Classifies an error as transient by default: <see cref="ErrorType.Timeout"/> and
    /// <see cref="ErrorType.Unexpected"/> are retryable and count against the circuit breaker; every
    /// other type is treated as a permanent business outcome.
    /// </summary>
    /// <param name="error">The error to classify.</param>
    /// <returns><c>true</c> when the error is considered transient; otherwise <c>false</c>.</returns>
    public static bool IsTransient(Error error)
        => error.Type is ErrorType.Timeout or ErrorType.Unexpected;
}
