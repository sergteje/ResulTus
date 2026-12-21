// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;

namespace ResulTus.Resilience;

/// <summary>
/// One policy execution's telemetry scope: opens the <c>Resilience.Execute</c> activity, opens
/// <c>Resilience.Attempt</c> activities through <see cref="StartAttempt"/>, and records the
/// execution metrics and tags when disposed.
/// </summary>
internal sealed class TelemetryScope : IDisposable
{
    private readonly Activity? _activity;
    private readonly string _policyName;
    private readonly TimeProvider _timeProvider;
    private readonly long _startTimestamp;
    private string _outcome = "failure";
    private Error? _failure;
    private int _attempts;

    internal TelemetryScope(string policyName, TimeProvider timeProvider)
    {
        _policyName = policyName;
        _timeProvider = timeProvider;
        _activity = ResilienceTelemetry.ActivitySource.StartActivity("Resilience.Execute", ActivityKind.Internal);
        _activity?.SetTag("resilience.policy", policyName);
        _startTimestamp = timeProvider.GetTimestamp();
    }

    internal Activity? StartAttempt(int attempt)
    {
        _attempts = attempt;
        var activity = ResilienceTelemetry.ActivitySource.StartActivity("Resilience.Attempt", ActivityKind.Internal);
        activity?.SetTag("resilience.policy", _policyName);
        activity?.SetTag("resilience.attempt", attempt);
        return activity;
    }

    internal void RecordAttempt(string outcome)
    {
        var tags = new TagList
        {
            { "resilience.policy", _policyName },
            { "resilience.outcome", outcome },
        };
        ResilienceTelemetry.Attempts.Add(1, tags);
    }

    internal void SetOutcome(string outcome, Error? failure = null)
    {
        _outcome = outcome;
        _failure = failure;
    }

    public void Dispose()
    {
        _activity?.SetTag("resilience.outcome", _outcome);
        _activity?.SetTag("resilience.attempts", _attempts);
        if (_failure is { } error)
        {
            _activity?.SetTag("resilience.error.code", error.Code);
            _activity?.SetTag("resilience.error.type", error.Type.ToString());
        }

        var tags = new TagList
        {
            { "resilience.policy", _policyName },
            { "resilience.outcome", _outcome },
        };
        ResilienceTelemetry.Executions.Add(1, tags);
        ResilienceTelemetry.ExecutionDuration.Record(
            _timeProvider.GetElapsedTime(_startTimestamp).TotalSeconds,
            tags);
        _activity?.Dispose();
    }
}
