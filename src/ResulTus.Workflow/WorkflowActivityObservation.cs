// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;

namespace ResulTus.Workflow;

/// <summary>Maps a structural workflow observation to bounded metadata on an existing activity.</summary>
internal static class WorkflowActivityObservation
{
    private const int MaxPathLength = 128;

    internal static void Record(Activity activity, WorkflowObservation observation)
    {
        // These are event attributes, not span tags or metric dimensions. Structural positions
        // are independent of request data; cap the length for deeply nested configurations.
        var tags = new ActivityTagsCollection
        {
            { "resultus.workflow.operation", observation.Operation.ToString() },
            { "resultus.workflow.kind", observation.Kind.ToString() },
            { "resultus.workflow.path", observation.Path.Length <= MaxPathLength ? observation.Path : "overflow" }
        };
        activity.AddEvent(new ActivityEvent("resultus.workflow.operation", tags: tags));
    }
}
