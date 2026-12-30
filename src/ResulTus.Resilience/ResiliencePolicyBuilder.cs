// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience;

/// <summary>
/// Builds a <see cref="ResiliencePolicy"/> from explicit retry, per-attempt timeout and circuit
/// breaker settings. The builder can be reused; <see cref="Build"/> snapshots the configuration and
/// creates fresh circuit breaker state.
/// </summary>
public sealed class ResiliencePolicyBuilder
{
    // Task.Delay and platform timers support at most 2^32 - 2 milliseconds.
    private static readonly TimeSpan _maximumTimerDelay = TimeSpan.FromMilliseconds(4_294_967_294);

    private Func<Error, bool> _isTransient = ResilienceErrors.IsTransient;
    private TimeProvider _timeProvider = TimeProvider.System;
    private int _retryMaxAttempts = 1;
    private TimeSpan _retryBaseDelay = TimeSpan.FromMilliseconds(100);
    private double _retryBackoffFactor = 2.0;
    private TimeSpan _retryMaxDelay = TimeSpan.FromSeconds(30);
    private TimeSpan? _timeout;
    private TimeSpan? _deadline;
    private int _circuitFailureThreshold;
    private TimeSpan _circuitOpenDuration;
    private bool _circuitConfigured;
    private int _hedgeMaxAttempts = 1;
    private TimeSpan _hedgeDelay;
    private int _ratePermitLimit;
    private TimeSpan _rateWindow;
    private int _rateQueueLimit;
    private bool _rateConfigured;
    private string? _telemetryName;
    private Action<RetryAttempt>? _onRetry;
    private Type? _typedRetryErrorType;
    private Action<int, int, TimeSpan, object?>? _typedOnRetry;

    /// <summary>
    /// Configures retry with exponential backoff.
    /// </summary>
    /// <param name="maxAttempts">The total number of attempts, including the first; must be at least 1.</param>
    /// <param name="baseDelay">The delay before the first retry; defaults to 100 ms (maximum 4294967294 ms).</param>
    /// <param name="backoffFactor">The exponential multiplier; must be at least 1; defaults to 2.</param>
    /// <param name="maxDelay">The delay cap; defaults to 30 s, or to <paramref name="baseDelay"/> when that is larger. When supplied it must be at least <paramref name="baseDelay"/> and at most 4294967294 ms.</param>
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
        if (resolvedBaseDelay < TimeSpan.Zero || resolvedBaseDelay > _maximumTimerDelay)
        {
            throw new ArgumentOutOfRangeException(nameof(baseDelay), resolvedBaseDelay, "BaseDelay must be between zero and the platform timer limit (4294967294 ms).");
        }

        if (backoffFactor < 1.0 || double.IsNaN(backoffFactor) || double.IsInfinity(backoffFactor))
        {
            throw new ArgumentOutOfRangeException(nameof(backoffFactor), backoffFactor, "BackoffFactor must be a finite value of at least 1.");
        }

        if (resolvedMaxDelay < resolvedBaseDelay || resolvedMaxDelay > _maximumTimerDelay)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDelay), resolvedMaxDelay, "MaxDelay must be at least BaseDelay and at most the platform timer limit (4294967294 ms).");
        }

        _retryMaxAttempts = maxAttempts;
        _retryBaseDelay = resolvedBaseDelay;
        _retryBackoffFactor = backoffFactor;
        _retryMaxDelay = resolvedMaxDelay;
        return this;
    }

    /// <summary>
    /// Registers a callback that observes each retry before its delay runs. Calling this method
    /// again replaces the previous callback.
    /// </summary>
    /// <param name="onRetry">
    /// Receives the failed attempt, maximum attempts, computed delay and, for the unit and
    /// <see cref="Result{T}"/> tiers, the failed <see cref="Error"/>.
    /// </param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="onRetry"/> is <c>null</c>.</exception>
    /// <remarks>
    /// The callback is not invoked on success, for non-transient failures, after the final attempt,
    /// for rate-limit or open-circuit rejections, or when the operation throws or is canceled.
    /// Exceptions thrown by the callback propagate unchanged and the delay is not awaited.
    /// </remarks>
    public ResiliencePolicyBuilder OnRetry(Action<RetryAttempt> onRetry)
    {
        ArgumentNullException.ThrowIfNull(onRetry);
        _onRetry = onRetry;
        return this;
    }

    /// <summary>
    /// Registers a typed retry observer that receives the failed typed error for
    /// <see cref="Result{TSuccess,TError}"/> executions whose <typeparamref name="TError"/> matches.
    /// Calling this method again replaces the previous typed observer.
    /// </summary>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="onRetry">Receives the failed attempt, maximum attempts, computed delay and typed error.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="onRetry"/> is <c>null</c>.</exception>
    /// <remarks>
    /// A typed execution whose error type matches invokes only this typed observer; other tiers and
    /// typed executions with another error type keep using the untyped <see cref="OnRetry(Action{RetryAttempt})"/>
    /// observer. The callback is not invoked on success, for non-transient failures, after the final
    /// attempt, for rate-limit or open-circuit rejections, or when the operation throws or is
    /// canceled. Exceptions thrown by the callback propagate unchanged and the delay is not awaited.
    /// </remarks>
    public ResiliencePolicyBuilder OnRetry<TError>(Action<RetryAttempt<TError>> onRetry)
    {
        ArgumentNullException.ThrowIfNull(onRetry);
        _typedRetryErrorType = typeof(TError);
        _typedOnRetry = (attempt, maxAttempts, delay, error) =>
            onRetry(new RetryAttempt<TError>(attempt, maxAttempts, delay, (TError)error!));
        return this;
    }

    /// <summary>
    /// Applies the non-null values of <paramref name="options"/> to this builder.
    /// </summary>
    /// <param name="options">The configuration values to apply; every property is optional.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured value is out of range.</exception>
    public ResiliencePolicyBuilder Configure(ResilienceOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.RetryMaxAttempts.HasValue
            || options.RetryBaseDelay.HasValue
            || options.RetryBackoffFactor.HasValue
            || options.RetryMaxDelay.HasValue)
        {
            Retry(
                options.RetryMaxAttempts ?? 1,
                options.RetryBaseDelay,
                options.RetryBackoffFactor ?? 2.0,
                options.RetryMaxDelay);
        }

        if (options.Timeout.HasValue)
        {
            Timeout(options.Timeout.Value);
        }

        if (options.Deadline.HasValue)
        {
            Deadline(options.Deadline.Value);
        }

        if (options.CircuitBreakerFailureThreshold.HasValue || options.CircuitBreakerOpenDuration.HasValue)
        {
            CircuitBreaker(
                options.CircuitBreakerFailureThreshold ?? 0,
                options.CircuitBreakerOpenDuration ?? TimeSpan.Zero);
        }

        if (options.HedgeMaxAttempts.HasValue || options.HedgeDelay.HasValue)
        {
            Hedge(options.HedgeMaxAttempts ?? 1, options.HedgeDelay ?? TimeSpan.Zero);
        }

        if (options.RateLimitPermitLimit.HasValue
            || options.RateLimitWindow.HasValue
            || options.RateLimitQueueLimit.HasValue)
        {
            RateLimit(
                options.RateLimitPermitLimit ?? 0,
                options.RateLimitWindow ?? TimeSpan.Zero,
                options.RateLimitQueueLimit ?? 0);
        }

        if (options.TelemetryName is not null)
        {
            WithTelemetry(options.TelemetryName);
        }

        return this;
    }

    /// <summary>
    /// Configures a per-attempt timeout. Each retry gets a fresh timeout.
    /// </summary>
    /// <param name="timeout">The attempt timeout; must be positive and at most 4294967294 ms.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is outside the supported timer range.</exception>
    public ResiliencePolicyBuilder Timeout(TimeSpan timeout)
    {
        if (timeout <= TimeSpan.Zero || timeout > _maximumTimerDelay)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), timeout, "Timeout must be positive and at most the platform timer limit (4294967294 ms).");
        }

        _timeout = timeout;
        return this;
    }

    /// <summary>
    /// Configures a total execution deadline across admission, retries, hedging and execution.
    /// </summary>
    /// <param name="deadline">The operation budget; must be positive and at most 4294967294 ms.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="deadline"/> is outside the supported timer range.</exception>
    /// <remarks>Independent of <see cref="Timeout"/>; it cannot force synchronous work or guarantee that abandoned work stopped.</remarks>
    public ResiliencePolicyBuilder Deadline(TimeSpan deadline)
    {
        if (deadline <= TimeSpan.Zero || deadline > _maximumTimerDelay)
        {
            throw new ArgumentOutOfRangeException(nameof(deadline), deadline, "Deadline must be positive and at most the platform timer limit (4294967294 ms).");
        }

        _deadline = deadline;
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
    /// Configures hedging: up to <paramref name="maxHedgedAttempts"/> copies of the operation run
    /// staggered by <paramref name="hedgeDelay"/> inside each retry round; the first successful
    /// result wins and cancels the remaining copies.
    /// </summary>
    /// <param name="maxHedgedAttempts">Total copies per round, including the first; 1 disables hedging.</param>
    /// <param name="hedgeDelay">The delay between staggered copy starts; must be between zero and 4294967294 ms.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
    public ResiliencePolicyBuilder Hedge(int maxHedgedAttempts, TimeSpan hedgeDelay)
    {
        if (maxHedgedAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxHedgedAttempts), maxHedgedAttempts, "MaxHedgedAttempts must be at least 1.");
        }

        if (hedgeDelay < TimeSpan.Zero || hedgeDelay > _maximumTimerDelay)
        {
            throw new ArgumentOutOfRangeException(nameof(hedgeDelay), hedgeDelay, "HedgeDelay must be between zero and the platform timer limit (4294967294 ms).");
        }

        _hedgeMaxAttempts = maxHedgedAttempts;
        _hedgeDelay = hedgeDelay;
        return this;
    }

    /// <summary>
    /// Configures a fixed-window rate limiter: at most <paramref name="permitLimit"/> starts per
    /// <paramref name="window"/>, with up to <paramref name="queueLimit"/> callers waiting for the
    /// next window before failing fast.
    /// </summary>
    /// <param name="permitLimit">Permits available per window; must be at least 1.</param>
    /// <param name="window">The window length; must be positive and at most 4294967294 ms when queueing is enabled.</param>
    /// <param name="queueLimit">Maximum callers waiting for the next window; defaults to 0 (fail fast).</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
    public ResiliencePolicyBuilder RateLimit(int permitLimit, TimeSpan window, int queueLimit = 0)
    {
        if (permitLimit < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(permitLimit), permitLimit, "PermitLimit must be at least 1.");
        }

        if (window <= TimeSpan.Zero || (queueLimit > 0 && window > _maximumTimerDelay))
        {
            throw new ArgumentOutOfRangeException(nameof(window), window, "Window must be positive and, when queueing is enabled, at most the platform timer limit (4294967294 ms).");
        }

        if (queueLimit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(queueLimit), queueLimit, "QueueLimit must not be negative.");
        }

        _ratePermitLimit = permitLimit;
        _rateWindow = window;
        _rateQueueLimit = queueLimit;
        _rateConfigured = true;
        return this;
    }

    /// <summary>
    /// Enables in-box <see cref="System.Diagnostics.ActivitySource"/> and
    /// <see cref="System.Diagnostics.Metrics.Meter"/> telemetry for this policy under the given name.
    /// </summary>
    /// <param name="policyName">The policy name attached to activities and metrics; must not be blank.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="policyName"/> is null or whitespace.</exception>
    public ResiliencePolicyBuilder WithTelemetry(string policyName)
    {
        if (string.IsNullOrWhiteSpace(policyName))
        {
            throw new ArgumentException("The policy name is required.", nameof(policyName));
        }

        _telemetryName = policyName;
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
    /// Replaces the clock used for retry delays, timeout/deadline timers and circuit-open windows.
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
            _deadline,
            _circuitConfigured ? new CircuitBreaker(_circuitFailureThreshold, _circuitOpenDuration) : null,
            _hedgeMaxAttempts,
            _hedgeDelay,
            _rateConfigured ? new FixedWindowRateLimiter(_ratePermitLimit, _rateWindow, _rateQueueLimit, _timeProvider) : null,
            _telemetryName,
            _onRetry,
            _typedRetryErrorType,
            _typedOnRetry);
}
