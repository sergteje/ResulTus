// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience;

/// <summary>
/// Builds a <see cref="ResiliencePolicy"/> from explicit retry, per-attempt timeout and circuit
/// breaker settings. The builder can be reused; <see cref="Build"/> snapshots the configuration and
/// creates fresh circuit breaker state.
/// </summary>
public sealed class ResiliencePolicyBuilder
{
    private Func<Error, bool> _isTransient = ResilienceErrors.IsTransient;
    private TimeProvider _timeProvider = TimeProvider.System;
    private int _retryMaxAttempts = 1;
    private TimeSpan _retryBaseDelay = TimeSpan.FromMilliseconds(100);
    private double _retryBackoffFactor = 2.0;
    private TimeSpan _retryMaxDelay = TimeSpan.FromSeconds(30);
    private TimeSpan? _timeout;
    private int _circuitFailureThreshold;
    private TimeSpan _circuitOpenDuration;
    private bool _circuitConfigured;

    /// <summary>
    /// Configures retry with exponential backoff.
    /// </summary>
    /// <param name="maxAttempts">The total number of attempts, including the first; must be at least 1.</param>
    /// <param name="baseDelay">The delay before the first retry; defaults to 100 ms.</param>
    /// <param name="backoffFactor">The exponential multiplier; must be at least 1; defaults to 2.</param>
    /// <param name="maxDelay">The delay cap; defaults to 30 s, or to <paramref name="baseDelay"/> when that is larger. When supplied it must be at least <paramref name="baseDelay"/>.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
    public ResiliencePolicyBuilder Retry(
        int maxAttempts,
        TimeSpan? baseDelay = null,
        double backoffFactor = 2.0,
        TimeSpan? maxDelay = null)
    {
        if (maxAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAttempts), maxAttempts, "MaxAttempts must be at least 1.");
        }

        var resolvedBaseDelay = baseDelay ?? TimeSpan.FromMilliseconds(100);
        var resolvedMaxDelay = maxDelay
            ?? (resolvedBaseDelay > TimeSpan.FromSeconds(30) ? resolvedBaseDelay : TimeSpan.FromSeconds(30));
        if (resolvedBaseDelay < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(baseDelay), resolvedBaseDelay, "BaseDelay must not be negative.");
        }

        if (backoffFactor < 1.0 || double.IsNaN(backoffFactor) || double.IsInfinity(backoffFactor))
        {
            throw new ArgumentOutOfRangeException(nameof(backoffFactor), backoffFactor, "BackoffFactor must be a finite value of at least 1.");
        }

        if (resolvedMaxDelay < resolvedBaseDelay)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDelay), resolvedMaxDelay, "MaxDelay must be at least BaseDelay.");
        }

        _retryMaxAttempts = maxAttempts;
        _retryBaseDelay = resolvedBaseDelay;
        _retryBackoffFactor = backoffFactor;
        _retryMaxDelay = resolvedMaxDelay;
        return this;
    }

    /// <summary>
    /// Configures a per-attempt timeout. Each retry gets a fresh timeout.
    /// </summary>
    /// <param name="timeout">The attempt timeout; must be greater than zero.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is not positive.</exception>
    public ResiliencePolicyBuilder Timeout(TimeSpan timeout)
    {
        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), timeout, "Timeout must be greater than zero.");
        }

        _timeout = timeout;
        return this;
    }

    /// <summary>
    /// Configures a circuit breaker over consecutive transient failures.
    /// </summary>
    /// <param name="failureThreshold">The number of consecutive transient failures that opens the circuit; must be at least 1.</param>
    /// <param name="openDuration">How long the circuit stays open before a half-open probe; must be greater than zero.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
    public ResiliencePolicyBuilder CircuitBreaker(int failureThreshold, TimeSpan openDuration)
    {
        if (failureThreshold < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(failureThreshold), failureThreshold, "FailureThreshold must be at least 1.");
        }

        if (openDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(openDuration), openDuration, "OpenDuration must be greater than zero.");
        }

        _circuitFailureThreshold = failureThreshold;
        _circuitOpenDuration = openDuration;
        _circuitConfigured = true;
        return this;
    }

    /// <summary>
    /// Replaces the default transient classifier used for <see cref="Error"/> outcomes.
    /// </summary>
    /// <param name="classifier">Returns <c>true</c> when an error may be retried and counts against the circuit breaker.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="classifier"/> is <c>null</c>.</exception>
    public ResiliencePolicyBuilder WithTransientClassifier(Func<Error, bool> classifier)
    {
        ArgumentNullException.ThrowIfNull(classifier);
        _isTransient = classifier;
        return this;
    }

    /// <summary>
    /// Replaces the clock used for retry delays, timeout timers and circuit-open windows.
    /// </summary>
    /// <param name="timeProvider">The clock to use; defaults to <see cref="TimeProvider.System"/>.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="timeProvider"/> is <c>null</c>.</exception>
    public ResiliencePolicyBuilder WithTimeProvider(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _timeProvider = timeProvider;
        return this;
    }

    /// <summary>
    /// Builds an immutable policy with fresh circuit breaker state.
    /// </summary>
    /// <returns>A new <see cref="ResiliencePolicy"/>.</returns>
    public ResiliencePolicy Build()
        => new(
            _isTransient,
            _timeProvider,
            _retryMaxAttempts,
            _retryBaseDelay,
            _retryBackoffFactor,
            _retryMaxDelay,
            _timeout,
            _circuitConfigured ? new CircuitBreaker(_circuitFailureThreshold, _circuitOpenDuration) : null);
}
