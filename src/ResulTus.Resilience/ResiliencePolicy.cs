// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience;

/// <summary>
/// Applies the configured retry, per-attempt timeout and circuit breaker policy to operations that
/// return a ResulTus <see cref="Result"/>. The policy is immutable apart from the thread-safe
/// circuit breaker state, so one instance can be shared across calls.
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
/// Operations are expected to return results rather than throw. Caller cancellation propagates as
/// <see cref="OperationCanceledException"/> and is never converted to a failure or retried; only a
/// timeout produced by the policy becomes <see cref="ResilienceErrors.Timeout"/>. Non-cancellation
/// exceptions propagate unchanged and are not retried.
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
    private readonly CircuitBreaker? _circuitBreaker;

    internal ResiliencePolicy(
        Func<Error, bool> isTransient,
        TimeProvider timeProvider,
        int retryMaxAttempts,
        TimeSpan retryBaseDelay,
        double retryBackoffFactor,
        TimeSpan retryMaxDelay,
        TimeSpan? timeout,
        CircuitBreaker? circuitBreaker)
    {
        _isTransient = isTransient;
        _timeProvider = timeProvider;
        _retryMaxAttempts = retryMaxAttempts;
        _retryBaseDelay = retryBaseDelay;
        _retryBackoffFactor = retryBackoffFactor;
        _retryMaxDelay = retryMaxDelay;
        _timeout = timeout;
        _circuitBreaker = circuitBreaker;
    }

    /// <summary>
    /// Executes a value-producing result operation returning <see cref="Task{TResult}"/>.
    /// </summary>
    /// <typeparam name="T">The success payload type.</typeparam>
    /// <param name="operation">The operation to execute, receiving the attempt cancellation token.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The operation's result, or a policy failure for timeout or an open circuit.</returns>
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
    /// <returns>The operation's result, or a policy failure for timeout or an open circuit.</returns>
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
    /// <returns>The operation's result, or a policy failure for timeout or an open circuit.</returns>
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
    /// <returns>The operation's result, or a policy failure for timeout or an open circuit.</returns>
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
    /// <param name="policyErrorFactory">Maps a policy error (timeout or open circuit) to <typeparamref name="TError"/>.</param>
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
    /// <param name="policyErrorFactory">Maps a policy error (timeout or open circuit) to <typeparamref name="TError"/>.</param>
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

    private async ValueTask<Result<T>> ExecuteCoreAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken)
    {
        var attempt = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            attempt++;

            var lease = default(CircuitLease);
            if (_circuitBreaker is not null)
            {
                lease = _circuitBreaker.TryEnter(_timeProvider);
                if (!lease.Allowed)
                {
                    return Result<T>.Failure(ResilienceErrors.CircuitOpen());
                }
            }

            Result<T> result;
            try
            {
                result = await ExecuteAttemptAsync(operation, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                _circuitBreaker?.ReleaseProbe(lease);
                throw;
            }

            if (result.IsSuccess)
            {
                _circuitBreaker?.RecordSuccess(lease);
                return result;
            }

            result.TryGetError(out var error);
            var transient = _isTransient(error);
            if (transient)
            {
                _circuitBreaker?.RecordFailure(lease, _timeProvider);
            }
            else
            {
                _circuitBreaker?.RecordSuccess(lease);
            }

            if (!transient || attempt >= _retryMaxAttempts)
            {
                return result;
            }

            var delay = ComputeDelay(attempt);
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, _timeProvider, cancellationToken).ConfigureAwait(false);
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

    private async ValueTask<Result<TSuccess, TError>> ExecuteTypedCoreAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        Func<TError, bool>? isRetryable,
        CancellationToken cancellationToken)
    {
        var attempt = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            attempt++;

            var lease = default(CircuitLease);
            if (_circuitBreaker is not null)
            {
                lease = _circuitBreaker.TryEnter(_timeProvider);
                if (!lease.Allowed)
                {
                    return Result<TSuccess, TError>.Failure(
                        policyErrorFactory(ResilienceErrors.CircuitOpen()));
                }
            }

            Result<TSuccess, TError> result;
            try
            {
                result = await ExecuteAttemptAsync(operation, policyErrorFactory, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch
            {
                _circuitBreaker?.ReleaseProbe(lease);
                throw;
            }

            if (result.IsSuccess)
            {
                _circuitBreaker?.RecordSuccess(lease);
                return result;
            }

            result.TryGetError(out var error);
            var transient = isRetryable is not null && error is not null && isRetryable(error!);
            if (transient)
            {
                _circuitBreaker?.RecordFailure(lease, _timeProvider);
            }
            else
            {
                _circuitBreaker?.RecordSuccess(lease);
            }

            if (!transient || attempt >= _retryMaxAttempts)
            {
                return result;
            }

            var delay = ComputeDelay(attempt);
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, _timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async ValueTask<Result<T>> ExecuteAttemptAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken)
    {
        if (_timeout is not { } timeout)
        {
            return await operation(cancellationToken).ConfigureAwait(false);
        }

        using var timeoutSource = new CancellationTokenSource();
        using var timer = _timeProvider.CreateTimer(
            static state => ((CancellationTokenSource)state!).Cancel(),
            timeoutSource,
            timeout,
            Timeout.InfiniteTimeSpan);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        try
        {
            return await operation(linked.Token).AsTask().WaitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeoutSource.IsCancellationRequested)
        {
            return Result<T>.Failure(ResilienceErrors.Timeout());
        }
    }

    private async ValueTask<Result<TSuccess, TError>> ExecuteAttemptAsync<TSuccess, TError>(
        Func<CancellationToken, ValueTask<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        CancellationToken cancellationToken)
    {
        if (_timeout is not { } timeout)
        {
            return await operation(cancellationToken).ConfigureAwait(false);
        }

        using var timeoutSource = new CancellationTokenSource();
        using var timer = _timeProvider.CreateTimer(
            static state => ((CancellationTokenSource)state!).Cancel(),
            timeoutSource,
            timeout,
            Timeout.InfiniteTimeSpan);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        try
        {
            return await operation(linked.Token).AsTask().WaitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeoutSource.IsCancellationRequested)
        {
            return Result<TSuccess, TError>.Failure(
                policyErrorFactory(ResilienceErrors.Timeout()));
        }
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
