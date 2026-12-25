// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience;

/// <summary>A lease acquired from the circuit breaker for one attempt.</summary>
internal readonly record struct CircuitLease(bool Allowed, bool IsProbe, long Generation)
{
    /// <summary>Represents a rejected attempt while the circuit is open or probing.</summary>
    public static CircuitLease Rejected => new(false, false, 0);
}

/// <summary>
/// Thread-safe circuit breaker over transient failures. Consecutive transient failures open the
/// circuit; the first call after the open window is a single half-open probe whose result either
/// closes or reopens the circuit. A generation counter makes stale completions from a previous
/// closed epoch harmless.
/// </summary>
internal sealed class CircuitBreaker
{
    private const int ClosedState = 0;
    private const int OpenState = 1;
    private const int HalfOpenState = 2;

    private readonly object _gate = new();
    private readonly int _failureThreshold;
    private readonly TimeSpan _openDuration;
    private int _state = ClosedState;
    private int _consecutiveFailures;
    private long _openedAt;
    private bool _probeInFlight;
    private long _generation;

    internal CircuitBreaker(int failureThreshold, TimeSpan openDuration)
    {
        _failureThreshold = failureThreshold;
        _openDuration = openDuration;
    }

    /// <summary>Requests permission to invoke the operation.</summary>
    /// <param name="timeProvider">The clock used to decide whether the open window elapsed.</param>
    /// <returns>An allowed lease (closed or probe) or a rejected lease.</returns>
    internal CircuitLease TryEnter(TimeProvider timeProvider)
    {
        lock (_gate)
        {
            if (_state == ClosedState)
            {
                return new CircuitLease(true, false, _generation);
            }

            if (_state == OpenState)
            {
                if (timeProvider.GetElapsedTime(_openedAt, timeProvider.GetTimestamp()) < _openDuration)
                {
                    return CircuitLease.Rejected;
                }

                _state = HalfOpenState;
                _probeInFlight = true;
                _generation++;
                return new CircuitLease(true, true, _generation);
            }

            if (_probeInFlight)
            {
                return CircuitLease.Rejected;
            }

            _probeInFlight = true;
            return new CircuitLease(true, true, _generation);
        }
    }

    /// <summary>Records a healthy outcome: success or a non-transient failure result.</summary>
    /// <param name="lease">The attempt lease.</param>
    internal void RecordSuccess(CircuitLease lease)
    {
        lock (_gate)
        {
            if (lease.Generation != _generation)
            {
                return;
            }

            if (_state == ClosedState)
            {
                _consecutiveFailures = 0;
            }
            else if (_state == HalfOpenState && lease.IsProbe)
            {
                _state = ClosedState;
                _probeInFlight = false;
                _consecutiveFailures = 0;
                _generation++;
            }
        }
    }

    /// <summary>Records a transient failure and opens or reopens the circuit at the threshold.</summary>
    /// <param name="lease">The attempt lease.</param>
    /// <param name="timeProvider">The clock used to set the open window.</param>
    internal void RecordFailure(CircuitLease lease, TimeProvider timeProvider)
    {
        lock (_gate)
        {
            if (lease.Generation != _generation)
            {
                return;
            }

            if (_state == ClosedState)
            {
                _consecutiveFailures++;
                if (_consecutiveFailures >= _failureThreshold)
                {
                    Open(timeProvider);
                }
            }
            else if (_state == HalfOpenState && lease.IsProbe)
            {
                Open(timeProvider);
            }
        }
    }

    /// <summary>Releases a half-open probe slot after cancellation or an exception without counting it.</summary>
    /// <param name="lease">The attempt lease.</param>
    internal void ReleaseProbe(CircuitLease lease)
    {
        lock (_gate)
        {
            if (lease.Generation == _generation && lease.IsProbe && _state == HalfOpenState)
            {
                _probeInFlight = false;
            }
        }
    }

    private void Open(TimeProvider timeProvider)
    {
        // Store a monotonic timestamp; wall-clock corrections must not change the open interval.
        var openedAt = timeProvider.GetTimestamp();
        _state = OpenState;
        _probeInFlight = false;
        _consecutiveFailures = 0;
        _openedAt = openedAt;
        _generation++;
    }
}
