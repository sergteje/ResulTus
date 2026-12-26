// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Workflow;

var increment = WorkflowBuilder<int>.Create().Then(state => Result<int>.Success(state + 1)).Build();
var workflow = WorkflowBuilder<int>.Create().ThenWorkflow(increment).Build();
var result = await workflow.ExecuteAsync(41);
if (!result.TryGetValue(out var value) || value != 42)
    throw new InvalidOperationException("Workflow execution failed.");
