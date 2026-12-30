// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience.Tests;

/// <summary>
/// A deterministic <see cref="TimeProvider"/>: manual for timers unless <see cref="AutoFire"/> is
/// set (used to let retry delays complete immediately while recording their durations), and
/// advanceable for timeout and circuit-open windows.
/// </summary>
internal sealed class TestTimeProvider : TimeProvider
{
    private readonly object _gate = new();
    private readonly List<TestTimer> _timers = [];
    private long _timestamp;
    private DateTimeOffset _utcNow = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    internal bool AutoFire { get; set; }

    internal Action? BeforeTimerReturns { get; set; }

    internal List<TimeSpan> RecordedDueTimes { get; } = [];

    internal TaskCompletionSource<bool> TimerCreated { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _utcNow;
        }
    }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp()
    {
        lock (_gate)
        {
            return _timestamp;
        }
    }

    internal int ActiveTimerCount
    {
        get
        {
            lock (_gate)
            {
                return _timers.Count;
            }
        }
    }

    // Model a delayed timer callback: only the monotonic clock advances.
    internal void AdvanceTimestamp(TimeSpan delta)
    {
        lock (_gate)
        {
            _timestamp += delta.Ticks;
        }
    }

    internal void AdjustUtc(TimeSpan delta)
    {
        lock (_gate)
        {
            _utcNow += delta;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new TestTimer(this, callback, state);
        var fireNow = false;

        lock (_gate)
        {
            _timers.Add(timer);
            if (dueTime != Timeout.InfiniteTimeSpan)
            {
                RecordedDueTimes.Add(dueTime);
                TimerCreated.TrySetResult(true);
                if (AutoFire)
                {
                    fireNow = true;
                }
                else
                {
                    timer.Schedule(_timestamp + dueTime.Ticks);
                }
            }
        }

        if (fireNow)
        {
            ThreadPool.QueueUserWorkItem(
                static state =>
                {
                    var (callback, argument) = ((TimerCallback, object?))state!;
                    callback(argument);
                },
                (callback, state));
        }

        BeforeTimerReturns?.Invoke();
        return timer;
    }

    internal void Advance(TimeSpan delta, bool firstOnly = false, Action? beforeFire = null)
    {
        List<TestTimer> due;

        lock (_gate)
        {
            TimerCreated = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _utcNow += delta;
            _timestamp += delta.Ticks;
            due = [];
            foreach (var timer in _timers)
            {
                if (timer.IsDue(_timestamp))
                {
                    timer.ClearSchedule();
                    due.Add(timer);
                    if (firstOnly)
                    {
                        break;
                    }
                }
            }
        }

        beforeFire?.Invoke();
        foreach (var timer in due)
        {
            timer.Fire();
        }
    }

    private void Unregister(TestTimer timer)
    {
        lock (_gate)
        {
            _timers.Remove(timer);
        }
    }

    private sealed class TestTimer : ITimer
    {
        private readonly TestTimeProvider _provider;
        private readonly TimerCallback _callback;
        private readonly object? _state;
        private long? _dueAt;

        internal TestTimer(TestTimeProvider provider, TimerCallback callback, object? state)
        {
            _provider = provider;
            _callback = callback;
            _state = state;
        }

        internal void Schedule(long dueAt) => _dueAt = dueAt;

        internal bool IsDue(long now) => _dueAt is { } due && due <= now;

        internal void ClearSchedule() => _dueAt = null;

        internal void Fire() => _callback(_state);

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            if (dueTime == Timeout.InfiniteTimeSpan)
            {
                ClearSchedule();
            }
            else
            {
                Schedule(_provider.GetTimestamp() + dueTime.Ticks);
            }

            return true;
        }

        public void Dispose() => _provider.Unregister(this);

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
