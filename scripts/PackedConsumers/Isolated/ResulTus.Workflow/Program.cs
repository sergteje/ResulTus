// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;
using ResulTus;
using ResulTus.Workflow;

var increment = WorkflowBuilder<int>.Create().Then(state => Result<int>.Success(state + 1)).Build();
var workflow = WorkflowBuilder<int>.Create().ThenWorkflow(increment).Build();
var events = new List<WorkflowObservation>();
var result = await workflow.ExecuteObservedAsync(41, events.Add);
if (events.Count != 4
    || events[1].Path != "0"
    || events[1].Operation != WorkflowObservationOperation.Step
    || events[1].Kind != WorkflowObservationKind.Started
    || events[3].Kind != WorkflowObservationKind.Succeeded)
    throw new InvalidOperationException("Workflow observation failed.");
if (!result.TryGetValue(out var value) || value != 42)
    throw new InvalidOperationException("Workflow execution failed.");

using var activity = new Activity("packed workflow").Start();
activity.IsAllDataRequested = true;
var correlated = await workflow.ExecuteWithActivityAsync(41);
if (!correlated.IsSuccess || activity.Events.Count() != 4
    || activity.Events.Any(e => e.Name != "resultus.workflow.operation"))
    throw new InvalidOperationException("Workflow activity correlation failed.");
