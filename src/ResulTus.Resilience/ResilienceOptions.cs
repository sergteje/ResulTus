// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience;

/// <summary>
/// Configuration values for a <see cref="ResiliencePolicy"/>, suitable for binding from
/// application configuration or options. Every property is optional; a value left <c>null</c>
/// leaves the builder's default or previously configured value untouched.
/// </summary>
/// <remarks>
/// Apply the values with <see cref="ResiliencePolicyBuilder.Configure"/> or one of the DI overloads
/// accepting <see cref="ResilienceOptions"/>. Invalid combinations (for example a circuit breaker
/// threshold without a duration) throw the same <c>ArgumentOutOfRangeException</c> as the matching
/// builder method.
/// </remarks>
public sealed class ResilienceOptions
{
    /// <summary>Gets or sets the total number of retry attempts, including the first; at least 1.</summary>
    public int? RetryMaxAttempts { get; set; }

    /// <summary>Gets or sets the delay before the first retry, at most 4294967294 ms.</summary>
    public TimeSpan? RetryBaseDelay { get; set; }

    /// <summary>Gets or sets the exponential backoff multiplier; at least 1.</summary>
    public double? RetryBackoffFactor { get; set; }

    /// <summary>Gets or sets the delay cap, at most 4294967294 ms.</summary>
    public TimeSpan? RetryMaxDelay { get; set; }

    /// <summary>Gets or sets the per-attempt timeout; must be positive and at most 4294967294 ms.</summary>
    public TimeSpan? Timeout { get; set; }

    /// <summary>Gets or sets the total execution deadline, independent of the per-attempt timeout; positive and at most 4294967294 ms.</summary>
    public TimeSpan? Deadline { get; set; }

    /// <summary>Gets or sets the consecutive transient failures that open the circuit breaker; at least 1.</summary>
    public int? CircuitBreakerFailureThreshold { get; set; }

    /// <summary>Gets or sets how long the circuit stays open; must be greater than zero.</summary>
    public TimeSpan? CircuitBreakerOpenDuration { get; set; }

    /// <summary>Gets or sets the number of copies per hedging round, including the first; at least 1.</summary>
    public int? HedgeMaxAttempts { get; set; }

    /// <summary>Gets or sets the delay between staggered hedged copies; between zero and 4294967294 ms.</summary>
    public TimeSpan? HedgeDelay { get; set; }

    /// <summary>Gets or sets the fixed-window rate limiter permit count per window; at least 1.</summary>
    public int? RateLimitPermitLimit { get; set; }

    /// <summary>Gets or sets the rate limiter window length; positive and at most 4294967294 ms with queueing.</summary>
    public TimeSpan? RateLimitWindow { get; set; }

    /// <summary>Gets or sets how many callers may wait for the next rate-limit window; not negative.</summary>
    public int? RateLimitQueueLimit { get; set; }

    /// <summary>Gets or sets the policy name attached to activities and metrics when telemetry is enabled.</summary>
    public string? TelemetryName { get; set; }
}
