// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Generic;
using System.Diagnostics;

namespace ResulTus.Diagnostics;

/// <summary>
/// Customizes the <see cref="Activity"/> a measured operation starts: its
/// <see cref="ActivityKind"/> and the custom tags written to it.
/// </summary>
/// <remarks>
/// <para>
/// Custom tags reach only the activity, never the metrics or the DiagnosticListener events: metric
/// series stay bounded by the outcome and error type, and the events keep their fixed shape. The
/// library's reserved <c>resul_tus.*</c> tags are written after the custom tags, so a custom tag
/// with the same key is overwritten by the measured outcome. Successful outcomes remove
/// reserved error tags.
/// </para>
/// <para>
/// Reuse one instance across calls; creating it in a hot path allocates the object and its tag
/// list. Passing a cached instance adds no per-call allocation when nobody listens.
/// </para>
/// </remarks>
public sealed class ResultDiagnosticsOptions
{
    /// <summary>
    /// Gets the kind of activity to start; defaults to <see cref="ActivityKind.Internal"/>.
    /// </summary>
    public ActivityKind ActivityKind { get; init; } = ActivityKind.Internal;

    /// <summary>
    /// Gets the custom tags written to the activity, or <c>null</c> for none.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, object?>>? Tags { get; init; }

    /// <summary>
    /// Gets whether to omit the library-generated error status description from activities,
    /// including exception messages. Defaults to <c>false</c> for compatibility.
    /// </summary>
    /// <remarks>
    /// Error codes and types, custom tags, operation names, diagnostic events and metrics remain
    /// unchanged. This option is not a general-purpose telemetry sanitizer.
    /// </remarks>
    public bool SuppressErrorMessages { get; init; }
}
