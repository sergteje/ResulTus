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

var loopEvents = new List<WorkflowObservation>();
var loop = WorkflowBuilder<int>.Create()
    .RepeatWhile(state => state < 3, 4, body => body.Then(state => Result<int>.Success(state + 1)))
    .Build();
var loopOutcome = await loop.ExecuteObservedAsync(0, loopEvents.Add);
if (!loopOutcome.TryGetValue(out var loopValue) || loopValue != 3
    || !loopEvents.Any(e => e.Path == "0/iteration/2/0" && e.Kind == WorkflowObservationKind.Succeeded)
    || !loopEvents.Any(e => e.Operation == WorkflowObservationOperation.Loop))
    throw new InvalidOperationException("Bounded workflow iteration failed.");

var loopUndoCount = 0;
var bounded = WorkflowBuilder<int>.Create()
    .RepeatWhile(_ => true, 2, body => body.ThenCompensated(
        state => Result<int>.Success(state + 1),
        _ => { loopUndoCount++; return Result.Success(); }))
    .Build();
var boundOutcome = await bounded.ExecuteAsync(0);
if (!boundOutcome.TryGetError(out var boundError) || boundError is null
    || boundError.Error.Code != "Workflow.IterationLimitExceeded" || loopUndoCount != 2)
    throw new InvalidOperationException("Bounded workflow limit and compensation failed.");
