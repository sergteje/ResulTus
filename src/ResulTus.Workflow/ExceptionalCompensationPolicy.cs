// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>Immutable opt-in policy for best-effort compensation during exceptional termination.</summary>
internal sealed class ExceptionalCompensationPolicy(
    TimeSpan cleanupTimeout,
    Action<Exception, Error?, Exception?>? reportFailure,
    TimeProvider timeProvider)
{
    private const int TimerPending = 0;
    private const int TimerRunning = 1;
    private const int CleanupFinished = 2;
    private const int TimerFinished = 3;
    private static readonly object _reportingFinished = new();

    internal async ValueTask CompensateAsync<TState>(
        TState state, List<CompensationEntry<TState>> compensations, Exception original,
        WorkflowObservationContext? observation)
    {
        if (compensations.Count == 0)
        {
            return;
        }

        try
        {
            // The caller's canceled token must never cancel the cleanup before it starts.
            var cleanup = new CancellationTokenSource();
            var timerState = TimerPending;
            object? callbackFailure = null;
            try
            {
                // Contain callback faults at the timer boundary, outside the async catch below.
                using var timer = timeProvider.CreateTimer(_ =>
                {
                    if (Interlocked.CompareExchange(ref timerState, TimerRunning, TimerPending) != TimerPending)
                    {
                        return;
                    }

                    AggregateException? failure = null;
                    try
                    {
                        cleanup.Cancel();
                    }
                    catch (AggregateException exception)
                    {
                        failure = exception;
                    }
                    finally
                    {
                        // Only the last owner disposes. Never wait for a non-cooperative callback.
                        if (Interlocked.Exchange(ref timerState, TimerFinished) == CleanupFinished)
                        {
                            cleanup.Dispose();
                        }
                    }

                    // Keep observer calls serialized with the compensation loop. If the callback
                    // finishes after cleanup, report its failure exactly once on this thread.
                    if (failure is not null &&
                        ReferenceEquals(Interlocked.CompareExchange(ref callbackFailure, failure, null), _reportingFinished))
                    {
                        Report(original, null, failure);
                    }
                }, null, cleanupTimeout, Timeout.InfiniteTimeSpan);
                for (var index = compensations.Count - 1; index >= 0; index--)
                {
                    if (cleanup.IsCancellationRequested)
                    {
                        Report(original, null, new TimeoutException("The compensation deadline expired; remaining steps were skipped."));
                        break;
                    }

                    try
                    {
                        var result = await (observation is null
                            ? compensations[index].InvokeAsync(state, cleanup.Token)
                            : observation.InvokeCompensationAsync(compensations[index], index, state, cleanup.Token))
                            .ConfigureAwait(false);
                        if (result.TryGetError(out var error))
                        {
                            Report(original, error, null);
                        }
                    }
                    catch (Exception compensationException)
                    {
                        Report(original, null, compensationException);
                    }
                }
            }
            finally
            {
                // A disposed timer may already have queued its callback. Claim disposal unless
                // cancellation is in flight; in that case the callback owns it on exit.
                if (Interlocked.Exchange(ref timerState, CleanupFinished) != TimerRunning)
                {
                    cleanup.Dispose();
                }

                if (Interlocked.Exchange(ref callbackFailure, _reportingFinished) is Exception failure)
                {
                    Report(original, null, failure);
                }
            }
        }
        catch (Exception cleanupException)
        {
            // Even failure to create or dispose the independent cleanup token cannot replace
            // the original exception (including OperationCanceledException).
            Report(original, null, cleanupException);
        }
    }

    private void Report(Exception original, Error? error, Exception? exception)
    {
        try
        {
            reportFailure?.Invoke(original, error, exception);
        }
        catch (Exception)
        {
            // The diagnostic observer is best effort; never mask the primary termination.
        }
    }
}
