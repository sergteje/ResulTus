// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;

namespace ResulTus.Resilience;

/// <summary>
/// Applies the configured retry, per-attempt timeout, circuit breaker, hedging and rate limiting
/// policy (plus an optional total execution deadline) to operations that return a ResulTus <see cref="Result"/>. The policy is immutable apart
/// from the thread-safe circuit breaker and rate limiter state, so one instance can be shared
/// across calls.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="ExecuteAsync{T}(Func{CancellationToken, Task{Result{T}}}, CancellationToken)"/> and its
/// overloads accept operations returning <see cref="Task"/>; the
/// <c>ExecuteValueTaskAsync</c> family accepts <see cref="ValueTask"/> operations directly. Both
/// return <see cref="ValueTask"/> so awaiting them does not force an extra allocation when the
/// operation completes synchronously.
/// </para>
/// <para>
/// Pipeline order per execution: rate limit permit, circuit breaker lease, then a retry round. A
/// round runs the operation once or, when hedging is configured, up to the hedged copy count; each
/// copy is bounded by the per-attempt timeout. Operations are expected to return results rather
/// than throw. Caller cancellation propagates as <see cref="OperationCanceledException"/> and is
/// never converted to a failure or retried; only a timeout produced by the policy becomes
/// <see cref="ResilienceErrors.Timeout"/>; the optional total deadline produces
/// <see cref="ResilienceErrors.DeadlineExceeded"/>. Non-cancellation exceptions propagate unchanged and are
/// not retried. A returned result is committed only after checking caller cancellation; a
/// cancellation already requested at that boundary leaves the circuit outcome unrecorded.
/// </para>
/// </remarks>
public sealed class ResiliencePolicy
{
    private readonly Func<Error, bool> _isTransient;
    private readonly TimeProvider _timeProvider;
    private readonly int _retryMaxAttempts;
    private readonly TimeSpan _retryBaseDelay;
    private readonly double _retryBackoffFactor;
    private readonly TimeSpan _retryMaxDelay;
    private readonly TimeSpan? _timeout;
    private readonly TimeSpan? _deadline;
    private readonly CircuitBreaker? _circuitBreaker;
    private readonly int _hedgeMaxAttempts;
    private readonly TimeSpan _hedgeDelay;
    private readonly FixedWindowRateLimiter? _rateLimiter;
    private readonly string? _telemetryName;
    private readonly Action<RetryAttempt>? _onRetry;
    private readonly Type? _typedRetryErrorType;
    private readonly Action<int, int, TimeSpan, object?>? _typedOnRetry;

    internal ResiliencePolicy(
        Func<Error, bool> isTransient,
        TimeProvider timeProvider,
        int retryMaxAttempts,
        TimeSpan retryBaseDelay,
        double retryBackoffFactor,
        TimeSpan retryMaxDelay,
        TimeSpan? timeout,
        TimeSpan? deadline,
        CircuitBreaker? circuitBreaker,
        int hedgeMaxAttempts,
        TimeSpan hedgeDelay,
        FixedWindowRateLimiter? rateLimiter,
        string? telemetryName,
        Action<RetryAttempt>? onRetry,
        Type? typedRetryErrorType,
        Action<int, int, TimeSpan, object?>? typedOnRetry)
    {
        _isTransient = isTransient;
        _timeProvider = timeProvider;
        _retryMaxAttempts = retryMaxAttempts;
        _retryBaseDelay = retryBaseDelay;
        _retryBackoffFactor = retryBackoffFactor;
        _retryMaxDelay = retryMaxDelay;
        _timeout = timeout;
        _deadline = deadline;
        _circuitBreaker = circuitBreaker;
        _hedgeMaxAttempts = hedgeMaxAttempts;
        _hedgeDelay = hedgeDelay;
        _rateLimiter = rateLimiter;
        _telemetryName = telemetryName;
        _onRetry = onRetry;
        _typedRetryErrorType = typedRetryErrorType;
        _typedOnRetry = typedOnRetry;
    }

    /// <summary>
    /// Executes a value-producing result operation returning <see cref="Task{TResult}"/>.
    /// </summary>
    /// <typeparam name="T">The success payload type.</typeparam>
    /// <param name="operation">The operation to execute, receiving the attempt cancellation token.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The operation's result, or a policy failure for timeout, deadline, rate limit or an open circuit.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="operation"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled the operation.</exception>
    public ValueTask<Result<T>> ExecuteAsync<T>(
        Func<CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return ExecuteCoreAsync<T>(token => new ValueTask<Result<T>>(operation(token)), cancellationToken);
    }

    /// <summary>
    /// Executes a value-producing result operation returning <see cref="ValueTask{TResult}"/>.
    /// </summary>
    /// <typeparam name="T">The success payload type.</typeparam>
    /// <param name="operation">The operation to execute, receiving the attempt cancellation token.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The operation's result, or a policy failure for timeout, deadline, rate limit or an open circuit.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="operation"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled the operation.</exception>
    public ValueTask<Result<T>> ExecuteValueTaskAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return ExecuteCoreAsync(operation, cancellationToken);
    }

    /// <summary>
    /// Executes a unit result operation returning <see cref="Task{TResult}"/>.
    /// </summary>
    /// <param name="operation">The operation to execute, receiving the attempt cancellation token.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The operation's result, or a policy failure for timeout, deadline, rate limit or an open circuit.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="operation"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled the operation.</exception>
    public ValueTask<Result> ExecuteAsync(
        Func<CancellationToken, Task<Result>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return ExecuteUnitCoreAsync(token => new ValueTask<Result>(operation(token)), cancellationToken);
    }

    /// <summary>
    /// Executes a unit result operation returning <see cref="ValueTask{TResult}"/>.
    /// </summary>
    /// <param name="operation">The operation to execute, receiving the attempt cancellation token.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The operation's result, or a policy failure for timeout, deadline, rate limit or an open circuit.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="operation"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled the operation.</exception>
    public ValueTask<Result> ExecuteValueTaskAsync(
        Func<CancellationToken, ValueTask<Result>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return ExecuteUnitCoreAsync(operation, cancellationToken);
    }

    /// <summary>
    /// Executes a typed result operation returning <see cref="Task{TResult}"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success payload type.</typeparam>
    /// <typeparam name="TError">The typed error type.</typeparam>
    /// <param name="operation">The operation to execute, receiving the attempt cancellation token.</param>
    /// <param name="policyErrorFactory">Maps a policy error (timeout, deadline, rate limit or open circuit) to <typeparamref name="TError"/>.</param>
    /// <param name="isRetryable">
    /// Classifies typed failures as transient; when <c>null</c>, failures are never retried and never
    /// count against the circuit breaker.
    /// </param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The operation's result, or a policy failure mapped through <paramref name="policyErrorFactory"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="operation"/> or <paramref name="policyErrorFactory"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled the operation.</exception>
    public ValueTask<Result<TSuccess, TError>> ExecuteAsync<TSuccess, TError>(
        Func<CancellationToken, Task<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        Func<TError, bool>? isRetryable = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(policyErrorFactory);
        return ExecuteTypedCoreAsync(
            token => new ValueTask<Result<TSuccess, TError>>(operation(token)),
            policyErrorFactory,
            isRetryable,
            cancellationToken);
    }

    /// <summary>
    /// Executes a typed result operation returning <see cref="ValueTask{TResult}"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success payload type.</typeparam>
    /// <typeparam name="TError">The typed error type.</typeparam>
    /// <param name="operation">The operation to execute, receiving the attempt cancellation token.</param>
    /// <param name="policyErrorFactory">Maps a policy error (timeout, deadline, rate limit or open circuit) to <typeparamref name="TError"/>.</param>
    /// <param name="isRetryable">
    /// Classifies typed failures as transient; when <c>null</c>, failures are never retried and never
    /// count against the circuit breaker.
    /// </param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The operation's result, or a policy failure mapped through <paramref name="policyErrorFactory"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="operation"/> or <paramref name="policyErrorFactory"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled the operation.</exception>
    public ValueTask<Result<TSuccess, TError>> ExecuteValueTaskAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        Func<TError, bool>? isRetryable = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(policyErrorFactory);
        return ExecuteTypedCoreAsync(operation, policyErrorFactory, isRetryable, cancellationToken);
    }

    private ValueTask<Result<T>> ExecuteCoreAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken)
        => _telemetryName is null
            ? ExecuteCoreWithDeadlineAsync(operation, cancellationToken, null)
            : ExecuteCoreTelemetryAsync(operation, cancellationToken);

    private async ValueTask<Result<T>> ExecuteCoreTelemetryAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken)
    {
        var telemetry = new TelemetryScope(_telemetryName!, _timeProvider);
        try
        {
            var result = await ExecuteCoreWithDeadlineAsync(operation, cancellationToken, telemetry)
                .ConfigureAwait(false);
            if (result.IsSuccess)
            {
                telemetry.SetOutcome("success");
            }
            else
            {
                result.TryGetError(out var error);
                telemetry.SetOutcome("failure", error);
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            telemetry.SetOutcome("canceled");
            throw;
        }
        finally
        {
            telemetry.Dispose();
        }
    }

    private ValueTask<Result<T>> ExecuteCoreWithDeadlineAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken,
        TelemetryScope? telemetry)
        => _deadline is { } duration
            ? ExecuteCoreBoundedAsync(operation, cancellationToken, telemetry, duration)
            : ExecuteCoreLoopAsync(operation, cancellationToken, telemetry);

    // Keep captured state on the opt-in path only.
    private ValueTask<Result<T>> ExecuteCoreBoundedAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken,
        TelemetryScope? telemetry,
        TimeSpan duration)
        => ExecuteWithDeadlineAsync(
            duration, cancellationToken,
            deadline => ExecuteCoreLoopAsync(operation, deadline.Token, telemetry, deadline),
            static () => Result<T>.Failure(ResilienceErrors.DeadlineExceeded()));

    private async ValueTask<Result<T>> ExecuteCoreLoopAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken,
        TelemetryScope? telemetry,
        OperationDeadline? deadline = null)
    {
        var attempt = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            deadline?.Check();

            if (_rateLimiter is not null)
            {
                var acquired = await _rateLimiter.TryAcquireAsync(cancellationToken).ConfigureAwait(false);
                deadline?.Check();
                if (!acquired)
                {
                    return Result<T>.Failure(ResilienceErrors.RateLimited());
                }
            }

            var lease = default(CircuitLease);
            if (_circuitBreaker is not null)
            {
                lease = _circuitBreaker.TryEnter(_timeProvider);
                if (!lease.Allowed)
                {
                    deadline?.Check();
                    return Result<T>.Failure(ResilienceErrors.CircuitOpen());
                }
            }

            attempt++;

            Result<T> result;
            Error error;
            bool transient;
            try
            {
                result = await ExecuteAttemptAsync(operation, cancellationToken, telemetry, attempt, deadline)
                    .ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                deadline?.Check();

                if (result.IsSuccess)
                {
                    _circuitBreaker?.RecordSuccess(lease);
                    return result;
                }

                result.TryGetError(out error);
                transient = _isTransient(error);
                deadline?.Check();
                if (transient)
                {
                    _circuitBreaker?.RecordFailure(lease, _timeProvider);
                }
                else
                {
                    _circuitBreaker?.RecordSuccess(lease);
                }
            }
            catch
            {
                _circuitBreaker?.ReleaseProbe(lease);
                throw;
            }

            if (!transient || attempt >= _retryMaxAttempts)
            {
                return result;
            }

            var delay = ComputeDelay(attempt);
            var wait = delay;
            if (deadline is not null)
            {
                delay = deadline.CapDelay(delay, out wait);
                deadline.Check();
            }
            _onRetry?.Invoke(new RetryAttempt(attempt, _retryMaxAttempts, delay, error));
            deadline?.Check();
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, _timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async ValueTask<Result> ExecuteUnitCoreAsync(
        Func<CancellationToken, ValueTask<Result>> operation,
        CancellationToken cancellationToken)
    {
        var result = await ExecuteCoreAsync<bool>(
            async token =>
            {
                var outcome = await operation(token).ConfigureAwait(false);
                if (outcome.IsSuccess)
                {
                    return Result<bool>.Success(true);
                }

                outcome.TryGetError(out var error);
                return Result<bool>.Failure(error);
            },
            cancellationToken).ConfigureAwait(false);

        if (result.IsSuccess)
        {
            return Result.Success();
        }

        result.TryGetError(out var failure);
        return Result.Failure(failure);
    }

    private ValueTask<Result<TSuccess, TError>> ExecuteTypedCoreAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        Func<TError, bool>? isRetryable,
        CancellationToken cancellationToken)
        => _telemetryName is null
            ? ExecuteTypedCoreWithDeadlineAsync(operation, policyErrorFactory, isRetryable, cancellationToken, null)
            : ExecuteTypedCoreTelemetryAsync(operation, policyErrorFactory, isRetryable, cancellationToken);

    private async ValueTask<Result<TSuccess, TError>> ExecuteTypedCoreTelemetryAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        Func<TError, bool>? isRetryable,
        CancellationToken cancellationToken)
    {
        var telemetry = new TelemetryScope(_telemetryName!, _timeProvider);
        try
        {
            var result = await ExecuteTypedCoreWithDeadlineAsync(
                operation,
                policyErrorFactory,
                isRetryable,
                cancellationToken,
                telemetry).ConfigureAwait(false);
            telemetry.SetOutcome(result.IsSuccess ? "success" : "failure");
            return result;
        }
        catch (OperationCanceledException)
        {
            telemetry.SetOutcome("canceled");
            throw;
        }
        finally
        {
            telemetry.Dispose();
        }
    }

    private ValueTask<Result<TSuccess, TError>> ExecuteTypedCoreWithDeadlineAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        Func<TError, bool>? isRetryable,
        CancellationToken cancellationToken,
        TelemetryScope? telemetry)
        => _deadline is { } duration
            ? ExecuteTypedCoreBoundedAsync(operation, policyErrorFactory, isRetryable, cancellationToken, telemetry, duration)
            : ExecuteTypedCoreLoopAsync(operation, policyErrorFactory, isRetryable, cancellationToken, telemetry);

    private ValueTask<Result<TSuccess, TError>> ExecuteTypedCoreBoundedAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        Func<TError, bool>? isRetryable,
        CancellationToken cancellationToken,
        TelemetryScope? telemetry,
        TimeSpan duration)
        => ExecuteWithDeadlineAsync(
            duration, cancellationToken,
            deadline => ExecuteTypedCoreLoopAsync(
                operation, policyErrorFactory, isRetryable, deadline.Token, telemetry, deadline),
            () => Result<TSuccess, TError>.Failure(policyErrorFactory(ResilienceErrors.DeadlineExceeded())));

    private async ValueTask<Result<TSuccess, TError>> ExecuteTypedCoreLoopAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        Func<TError, bool>? isRetryable,
        CancellationToken cancellationToken,
        TelemetryScope? telemetry,
        OperationDeadline? deadline = null)
    {
        var attempt = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            deadline?.Check();

            if (_rateLimiter is not null)
            {
                var acquired = await _rateLimiter.TryAcquireAsync(cancellationToken).ConfigureAwait(false);
                deadline?.Check();
                if (!acquired)
                {
                    var rejection = Result<TSuccess, TError>.Failure(
                        policyErrorFactory(ResilienceErrors.RateLimited()));
                    deadline?.Check();
                    return rejection;
                }
            }

            var lease = default(CircuitLease);
            if (_circuitBreaker is not null)
            {
                lease = _circuitBreaker.TryEnter(_timeProvider);
                if (!lease.Allowed)
                {
                    deadline?.Check();
                    var rejection = Result<TSuccess, TError>.Failure(
                        policyErrorFactory(ResilienceErrors.CircuitOpen()));
                    deadline?.Check();
                    return rejection;
                }
            }

            attempt++;

            Result<TSuccess, TError> result;
            TError? error;
            bool transient;
            try
            {
                result = await ExecuteAttemptAsync(
                    operation,
                    policyErrorFactory,
                    cancellationToken,
                    telemetry,
                    attempt,
                    deadline).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                deadline?.Check();

                if (result.IsSuccess)
                {
                    _circuitBreaker?.RecordSuccess(lease);
                    return result;
                }

                result.TryGetError(out error);
                transient = isRetryable is not null && isRetryable(error!);
                deadline?.Check();
                if (transient)
                {
                    _circuitBreaker?.RecordFailure(lease, _timeProvider);
                }
                else
                {
                    _circuitBreaker?.RecordSuccess(lease);
                }
            }
            catch
            {
                _circuitBreaker?.ReleaseProbe(lease);
                throw;
            }

            if (!transient || attempt >= _retryMaxAttempts)
            {
                return result;
            }

            var delay = ComputeDelay(attempt);
            var wait = delay;
            if (deadline is not null)
            {
                delay = deadline.CapDelay(delay, out wait);
                deadline.Check();
            }
            NotifyTypedRetry(attempt, delay, error!);
            deadline?.Check();
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, _timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private void NotifyTypedRetry<TError>(int attempt, TimeSpan delay, TError error)
    {
        if (_typedOnRetry is not null && _typedRetryErrorType == typeof(TError))
        {
            _typedOnRetry(attempt, _retryMaxAttempts, delay, error);
            return;
        }

        _onRetry?.Invoke(new RetryAttempt(attempt, _retryMaxAttempts, delay));
    }

    private ValueTask<Result<T>> ExecuteAttemptAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken,
        TelemetryScope? telemetry,
        int attempt,
        OperationDeadline? deadline)
        => telemetry is null
            ? ExecuteAttemptCoreAsync(operation, cancellationToken, deadline)
            : ExecuteInstrumentedAttemptAsync(operation, cancellationToken, telemetry, attempt, deadline);

    private async ValueTask<Result<T>> ExecuteInstrumentedAttemptAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken,
        TelemetryScope telemetry,
        int attempt,
        OperationDeadline? deadline)
    {
        using var activity = telemetry.StartAttempt(attempt);
        var outcome = "failure";
        try
        {
            var result = await ExecuteAttemptCoreAsync(operation, cancellationToken, deadline).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            deadline?.Check();
            outcome = result.IsSuccess ? "success" : "failure";
            return result;
        }
        catch (OperationCanceledException)
        {
            outcome = "canceled";
            throw;
        }
        finally
        {
            activity?.SetTag("resilience.outcome", outcome);
            telemetry.RecordAttempt(outcome);
        }
    }

    private ValueTask<Result<T>> ExecuteAttemptCoreAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken,
        OperationDeadline? deadline)
        => _hedgeMaxAttempts <= 1
            ? ExecuteTimedOperationAsync(operation, cancellationToken, deadline)
            : ExecuteHedgedAsync(
                token => ExecuteTimedOperationAsync(operation, token, deadline),
                static result => result.IsSuccess,
                cancellationToken,
                deadline);

    private ValueTask<Result<TSuccess, TError>> ExecuteAttemptAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        CancellationToken cancellationToken,
        TelemetryScope? telemetry,
        int attempt,
        OperationDeadline? deadline)
        => telemetry is null
            ? ExecuteAttemptCoreAsync(operation, policyErrorFactory, cancellationToken, deadline)
            : ExecuteInstrumentedAttemptAsync(operation, policyErrorFactory, cancellationToken, telemetry, attempt, deadline);

    private async ValueTask<Result<TSuccess, TError>> ExecuteInstrumentedAttemptAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        CancellationToken cancellationToken,
        TelemetryScope telemetry,
        int attempt,
        OperationDeadline? deadline)
    {
        using var activity = telemetry.StartAttempt(attempt);
        var outcome = "failure";
        try
        {
            var result = await ExecuteAttemptCoreAsync(operation, policyErrorFactory, cancellationToken, deadline)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            deadline?.Check();
            outcome = result.IsSuccess ? "success" : "failure";
            return result;
        }
        catch (OperationCanceledException)
        {
            outcome = "canceled";
            throw;
        }
        finally
        {
            activity?.SetTag("resilience.outcome", outcome);
            telemetry.RecordAttempt(outcome);
        }
    }

    private ValueTask<Result<TSuccess, TError>> ExecuteAttemptCoreAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        CancellationToken cancellationToken,
        OperationDeadline? deadline)
        => _hedgeMaxAttempts <= 1
            ? ExecuteTimedOperationAsync(operation, policyErrorFactory, cancellationToken, deadline)
            : ExecuteHedgedAsync(
                token => ExecuteTimedOperationAsync(operation, policyErrorFactory, token, deadline),
                static result => result.IsSuccess,
                cancellationToken,
                deadline);

    private async ValueTask<TResponse> ExecuteHedgedAsync<TResponse>(
        Func<CancellationToken, ValueTask<TResponse>> operation,
        Func<TResponse, bool> isSuccess,
        CancellationToken cancellationToken,
        OperationDeadline? deadline)
    {
        using var hedgeSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var pending = new List<Task<TResponse>>(Math.Min(4, _hedgeMaxAttempts));
        var launched = 0;
        var lastFailure = default(TResponse);
        var hasFailure = false;

        void StartCopy()
        {
            deadline?.Check();
            launched++;
            pending.Add(operation(hedgeSource.Token).AsTask());
        }

        try
        {
            StartCopy();
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                deadline?.Check();

                if (pending.Count == 0)
                {
                    if (launched < _hedgeMaxAttempts)
                    {
                        StartCopy();
                        continue;
                    }

                    return hasFailure
                        ? lastFailure!
                        : throw new InvalidOperationException("Hedging completed without a result.");
                }

                Task<TResponse>? ready = null;
                foreach (var task in pending)
                {
                    if (task.IsCompleted)
                    {
                        ready = task;
                        break;
                    }
                }

                Task<TResponse> completed;
                if (ready is not null)
                {
                    completed = ready;
                }
                else if (launched < _hedgeMaxAttempts)
                {
                    using var delaySource = CancellationTokenSource.CreateLinkedTokenSource(hedgeSource.Token);
                    var anyPending = Task.WhenAny(pending);
                    var hedgeWait = _hedgeDelay;
                    if (deadline is not null)
                    {
                        deadline.CapDelay(_hedgeDelay, out hedgeWait);
                        deadline.Check();
                    }

                    var delayTask = Task.Delay(hedgeWait, _timeProvider, delaySource.Token);
                    var winner = await Task.WhenAny(anyPending, delayTask).ConfigureAwait(false);
                    if (winner == delayTask)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        StartCopy();
                        continue;
                    }

                    delaySource.Cancel();
                    completed = await anyPending.ConfigureAwait(false);
                }
                else
                {
                    completed = await Task.WhenAny(pending).WaitAsync(cancellationToken).ConfigureAwait(false);
                }

                cancellationToken.ThrowIfCancellationRequested();
                deadline?.Check();
                pending.Remove(completed);
                var outcome = await completed.ConfigureAwait(false);
                if (isSuccess(outcome))
                {
                    return outcome;
                }

                lastFailure = outcome;
                hasFailure = true;
            }
        }
        finally
        {
            try
            {
                hedgeSource.Cancel();
            }
            catch (AggregateException)
            {
                // User callbacks registered on the internal token may throw. Cleanup must not
                // replace a selected result, operation exception or caller cancellation.
                if (_telemetryName is not null
                    && Activity.Current is { } activity
                    && activity.Source == ResilienceTelemetry.ActivitySource
                    && activity.OperationName == "Resilience.Attempt")
                {
                    activity.AddEvent(new ActivityEvent("resilience.hedge.cancellation_callback_failed"));
                }
            }
            finally
            {
                foreach (var task in pending)
                {
                    Observe(task);
                }
            }
        }
    }

    private static void CancelTimedAttempt(object? state)
    {
        try
        {
            ((CancellationTokenSource)state!).Cancel();
        }
        catch (AggregateException)
        {
            // Cancellation is already visible. User callback failures must not escape the timer.
        }
        catch (ObjectDisposedException)
        {
            // A timer callback may have been queued just before successful completion.
        }
    }

    private async ValueTask<Result<T>> ExecuteTimedOperationAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken,
        OperationDeadline? deadline)
    {
        deadline?.Check();
        if (_timeout is not { } timeout)
        {
            return deadline is null
                ? await operation(cancellationToken).ConfigureAwait(false)
                : await AwaitDeadlineOperationAsync(operation, cancellationToken, deadline).ConfigureAwait(false);
        }

        using var timeoutSource = new CancellationTokenSource();
        using var timer = _timeProvider.CreateTimer(
            CancelTimedAttempt,
            timeoutSource,
            timeout,
            Timeout.InfiniteTimeSpan);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        Task<Result<T>>? operationTask = null;
        try
        {
            deadline?.Check();
            operationTask = operation(linked.Token).AsTask();
            var result = await operationTask.WaitAsync(linked.Token).ConfigureAwait(false);
            // WaitAsync accepts an already completed task even if its token has expired.
            cancellationToken.ThrowIfCancellationRequested();
            deadline?.Check();
            timeoutSource.Token.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException)
        {
            // Cancellation can abandon the wait without completing a non-cooperative operation.
            if (operationTask is not null)
            {
                Observe(operationTask);
            }

            deadline?.Check();
            if (!cancellationToken.IsCancellationRequested && timeoutSource.IsCancellationRequested)
            {
                return Result<T>.Failure(ResilienceErrors.Timeout());
            }

            throw;
        }
    }

    private async ValueTask<Result<TSuccess, TError>> ExecuteTimedOperationAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        CancellationToken cancellationToken,
        OperationDeadline? deadline)
    {
        deadline?.Check();
        if (_timeout is not { } timeout)
        {
            return deadline is null
                ? await operation(cancellationToken).ConfigureAwait(false)
                : await AwaitDeadlineOperationAsync(operation, cancellationToken, deadline).ConfigureAwait(false);
        }

        using var timeoutSource = new CancellationTokenSource();
        using var timer = _timeProvider.CreateTimer(
            CancelTimedAttempt,
            timeoutSource,
            timeout,
            Timeout.InfiniteTimeSpan);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        Task<Result<TSuccess, TError>>? operationTask = null;
        try
        {
            deadline?.Check();
            operationTask = operation(linked.Token).AsTask();
            var result = await operationTask.WaitAsync(linked.Token).ConfigureAwait(false);
            // WaitAsync accepts an already completed task even if its token has expired.
            cancellationToken.ThrowIfCancellationRequested();
            deadline?.Check();
            timeoutSource.Token.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException)
        {
            // Cancellation can abandon the wait without completing a non-cooperative operation.
            if (operationTask is not null)
            {
                Observe(operationTask);
            }

            deadline?.Check();
            if (!cancellationToken.IsCancellationRequested && timeoutSource.IsCancellationRequested)
            {
                return Result<TSuccess, TError>.Failure(
                    policyErrorFactory(ResilienceErrors.Timeout()));
            }

            throw;
        }
    }

    // The total budget encloses the same existing loop; only this boundary translates its
    // own cancellation into a terminal result, so retry classifiers never see the deadline.
    private async ValueTask<TResponse> ExecuteWithDeadlineAsync<TResponse>(
        TimeSpan duration,
        CancellationToken caller,
        Func<OperationDeadline, ValueTask<TResponse>> execute,
        Func<TResponse> deadlineFailure)
    {
        caller.ThrowIfCancellationRequested();
        using var deadline = new OperationDeadline(_timeProvider, duration, caller);
        try
        {
            deadline.Check();
            // The loop checks the budget before committing any outcome. Do not undo a result
            // whose commitment (including breaker bookkeeping) already passed that boundary.
            return await execute(deadline).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            caller.ThrowIfCancellationRequested();
            if (!deadline.IsExpired)
            {
                throw;
            }

            // Cancellation may be observed at the monotonic boundary before the timer callback.
            deadline.Cancel();
            caller.ThrowIfCancellationRequested();
            var failure = deadlineFailure();
            caller.ThrowIfCancellationRequested();
            return failure;
        }
    }

    private static async ValueTask<TResponse> AwaitDeadlineOperationAsync<TResponse>(
        Func<CancellationToken, ValueTask<TResponse>> operation,
        CancellationToken cancellationToken,
        OperationDeadline deadline)
    {
        cancellationToken.ThrowIfCancellationRequested();
        deadline.Check();
        var task = operation(cancellationToken).AsTask();
        try
        {
            var result = await task.WaitAsync(cancellationToken).ConfigureAwait(false);
            deadline.Check();
            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException)
        {
            Observe(task);
            throw;
        }
    }

    private sealed class OperationDeadline : IDisposable
    {
        private readonly TimeProvider _clock;
        private readonly long _started;
        private readonly TimeSpan _duration;
        private readonly CancellationToken _caller;
        private readonly CancellationTokenSource _source;
        private readonly CancellationToken _deadlineToken;
        private readonly CancellationTokenSource _linked;
        private readonly CancellationToken _linkedToken;
        private readonly ITimer _timer;

        internal OperationDeadline(TimeProvider clock, TimeSpan duration, CancellationToken caller)
        {
            _clock = clock;
            _duration = duration;
            _caller = caller;
            _started = clock.GetTimestamp();
            _source = new CancellationTokenSource();
            _deadlineToken = _source.Token;
            try
            {
                _linked = CancellationTokenSource.CreateLinkedTokenSource(caller, _deadlineToken);
                _linkedToken = _linked.Token;
            }
            catch
            {
                _source.Dispose();
                throw;
            }

            try
            {
                var remaining = duration - clock.GetElapsedTime(_started);
                // Platform timers truncate fractional milliseconds; rounding up prevents an early
                // deadline while monotonic admission/completion checks enforce its exact boundary.
                _timer = clock.CreateTimer(CancelTimedAttempt, _source, RoundTimerDelay(remaining), Timeout.InfiniteTimeSpan);
            }
            catch
            {
                _linked.Dispose();
                _source.Dispose();
                throw;
            }
        }

        internal CancellationToken Token => _linkedToken;

        internal bool IsExpired => _deadlineToken.IsCancellationRequested || _clock.GetElapsedTime(_started) >= _duration;

        internal void Check()
        {
            _caller.ThrowIfCancellationRequested();
            if (IsExpired)
            {
                Cancel();
                _caller.ThrowIfCancellationRequested();
                throw new OperationCanceledException(_deadlineToken);
            }
        }

        internal void Cancel() => CancelTimedAttempt(_source);

        internal TimeSpan CapDelay(TimeSpan delay, out TimeSpan wait)
        {
            Check();
            var remaining = _duration - _clock.GetElapsedTime(_started);
            if (remaining <= TimeSpan.Zero)
            {
                Check();
                wait = TimeSpan.Zero;
                return TimeSpan.Zero;
            }

            // Keep the exact planned delay for observers. Only the capped timer needs rounding:
            // Task.Delay truncates fractional milliseconds, which could wake before the budget.
            // The global token still cancels the wait and admission checks monotonic time again.
            if (delay < remaining)
            {
                wait = delay;
                return delay;
            }

            wait = RoundTimerDelay(remaining);
            return remaining;
        }

        private static TimeSpan RoundTimerDelay(TimeSpan duration)
            => duration <= TimeSpan.Zero
                ? TimeSpan.Zero
                : TimeSpan.FromMilliseconds((duration.Ticks + TimeSpan.TicksPerMillisecond - 1) / TimeSpan.TicksPerMillisecond);

        public void Dispose()
        {
            try
            {
                _timer.Dispose();
            }
            finally
            {
                _linked.Dispose();
                _source.Dispose();
            }
        }
    }

    private static void Observe(Task task)
    {
        if (task.IsCompleted)
        {
            _ = task.Exception;
            return;
        }

        _ = task.ContinueWith(
            static completed => _ = completed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private TimeSpan ComputeDelay(int failedAttempt)
    {
        if (_retryBaseDelay <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        var multiplier = Math.Pow(_retryBackoffFactor, failedAttempt - 1);
        var ticks = _retryBaseDelay.Ticks * multiplier;
        if (double.IsNaN(ticks) || double.IsInfinity(ticks) || ticks >= _retryMaxDelay.Ticks)
        {
            return _retryMaxDelay;
        }

        return TimeSpan.FromTicks((long)ticks);
    }
}
