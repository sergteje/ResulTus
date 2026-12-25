// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>Immutable opt-in policy for best-effort compensation during exceptional termination.</summary>
internal sealed class ExceptionalCompensationPolicy(
    TimeSpan cleanupTimeout,
    Action<Exception, Error?, Exception?>? reportFailure,
    TimeProvider timeProvider)
{
    internal async ValueTask CompensateAsync<TState>(
        TState state, List<CompensationEntry<TState>> compensations, Exception original)
    {
        if (compensations.Count == 0)
        {
            return;
        }

        try
        {
            // The caller's canceled token must never cancel the cleanup before it starts.
            using var cleanup = new CancellationTokenSource();
            // The token source's timed constructor invokes callbacks directly from the timer.
            // Contain callback faults at that boundary, where the outer async catch cannot see them.
            using var timer = timeProvider.CreateTimer(_ =>
            {
                try
                {
                    cleanup.Cancel();
                }
                catch (AggregateException callbackFailure)
                {
                    Report(original, null, callbackFailure);
                }
                catch (ObjectDisposedException)
                {
                    // Successful cleanup may dispose the source just before a queued timer fires.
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
                    var result = await compensations[index].InvokeAsync(state, cleanup.Token).ConfigureAwait(false);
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
