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
    private long? _windowStart;
    private int _used;
    private readonly LinkedList<TaskCompletionSource<bool>> _waiters = new();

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
        LinkedListNode<TaskCompletionSource<bool>>? position = null;
        try
        {
            while (true)
            {
                Task wait;
                lock (_gate)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var now = _timeProvider.GetTimestamp();
                    var elapsed = _windowStart is { } start ? _timeProvider.GetElapsedTime(start, now) : _window;
                    if (elapsed >= _window)
                    {
                        _windowStart = now;
                        _used = 0;
                        elapsed = TimeSpan.Zero;
                    }

                    // Defend against a custom provider violating its monotonic timestamp contract.
                    if (elapsed < TimeSpan.Zero)
                    {
                        elapsed = TimeSpan.Zero;
                    }

                    // Two nulls mean an uncontended arrival. Otherwise only the head can enter.
                    if (_waiters.First == position && _used < _permitLimit)
                    {
                        _used++;
                        if (position is not null)
                        {
                            Remove(position);
                            position = null;
                        }

                        return true;
                    }

                    if (position is null)
                    {
                        if (_waiters.Count >= _queueLimit)
                        {
                            return false;
                        }

                        position = _waiters.AddLast(new TaskCompletionSource<bool>(
                            TaskCreationOptions.RunContinuationsAsynchronously));
                    }

                    // Only the head needs a timer. Its successor rechecks the budget on handoff.
                    if (_waiters.First == position)
                    {
                        // Task.Delay truncates sub-millisecond durations. Round positive waits up
                        // so a coarse or manually advanced clock cannot spin at a window boundary.
                        var remainingTicks = (_window - elapsed).Ticks;
                        var delay = TimeSpan.FromMilliseconds(
                            (remainingTicks + TimeSpan.TicksPerMillisecond - 1) / TimeSpan.TicksPerMillisecond);
                        wait = Task.Delay(delay, _timeProvider, cancellationToken);
                    }
                    else
                    {
                        wait = position.Value.Task.WaitAsync(cancellationToken);
                    }
                }

                await wait.ConfigureAwait(false);
            }
        }
        finally
        {
            if (position is not null)
            {
                lock (_gate)
                {
                    Remove(position);
                }
            }
        }
    }

    // Called with _gate held for both admission and cancellation.
    private void Remove(LinkedListNode<TaskCompletionSource<bool>> position)
    {
        var wasFirst = _waiters.First == position;
        _waiters.Remove(position);
        if (wasFirst)
        {
            _waiters.First?.Value.TrySetResult(true);
        }
    }
}
