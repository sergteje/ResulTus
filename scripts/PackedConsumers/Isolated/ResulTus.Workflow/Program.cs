// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Workflow;

var workflow = WorkflowBuilder<int>.Create().Then(state => Result<int>.Success(state + 1)).Build();
var result = await workflow.ExecuteAsync(41);
if (!result.TryGetValue(out var value) || value != 42)
    throw new InvalidOperationException("Workflow execution failed.");
