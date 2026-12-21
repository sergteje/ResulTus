// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ResulTus.Resilience;

/// <summary>
/// Shared in-box instrumentation for resilience policies: one <see cref="ActivitySource"/> and one
/// <see cref="Meter"/> named <c>ResulTus.Resilience</c>. Instruments are cheap no-ops when no
/// listener is attached.
/// </summary>
internal static class ResilienceTelemetry
{
    internal const string Name = "ResulTus.Resilience";

    internal static readonly ActivitySource ActivitySource = new(Name);

    private static readonly Meter Meter = new(Name);

    internal static readonly Counter<long> Executions = Meter.CreateCounter<long>(
        "resilience.executions",
        description: "Number of resilience policy executions.");

    internal static readonly Counter<long> Attempts = Meter.CreateCounter<long>(
        "resilience.attempts",
        description: "Number of resilience policy attempts.");

    internal static readonly Histogram<double> ExecutionDuration = Meter.CreateHistogram<double>(
        "resilience.execution.duration",
        unit: "s",
        description: "Duration of resilience policy executions in seconds.");
}
