// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience;

/// <summary>
/// A fixed-window permit limiter with a bounded waiting queue. At most <c>permitLimit</c> starts
/// are allowed per <c>window</c>; overflow callers wait up to <c>queueLimit</c> positions and fail
/// fast when the queue is full. Time is read and delayed through <see cref="TimeProvider"/>.
/// </summary>
internal sealed class FixedWindowRateLimiter
{
    private readonly object _gate = new();
    private readonly int _permitLimit;
    private readonly TimeSpan _window;
    private readonly int _queueLimit;
    private readonly TimeProvider _timeProvider;
    private DateTimeOffset _windowStart;
    private int _used;
    private int _queued;

    internal FixedWindowRateLimiter(int permitLimit, TimeSpan window, int queueLimit, TimeProvider timeProvider)
    {
        _permitLimit = permitLimit;
        _window = window;
        _queueLimit = queueLimit;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Acquires one permit, waiting for the next window when the current one is exhausted.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait without consuming a queue slot.</param>
    /// <returns>
    /// <c>true</c> when a permit was acquired; <c>false</c> when the queue was full and the caller
    /// must fail fast. Caller cancellation propagates as <see cref="OperationCanceledException"/>.
    /// </returns>
    internal async ValueTask<bool> TryAcquireAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            TimeSpan wait;
            lock (_gate)
            {
                var now = _timeProvider.GetUtcNow();
                if (now >= _windowStart + _window)
                {
                    _windowStart = now;
                    _used = 0;
                }

                if (_queued == 0 && _used < _permitLimit)
                {
                    _used++;
                    return true;
                }

                if (_queued >= _queueLimit)
                {
                    return false;
                }

                _queued++;
                wait = _windowStart + _window - now;
            }

            try
            {
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, _timeProvider, cancellationToken).ConfigureAwait(false);
                }
            }
            catch
            {
                lock (_gate)
                {
                    _queued--;
                }

                throw;
            }

            lock (_gate)
            {
                _queued--;
            }
        }
    }
}
