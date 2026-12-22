// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow.Tests;

/// <summary>Test-only wrapper that supplies the xUnit test cancellation token.</summary>
internal static class WorkflowTestExtensions
{
    internal static ValueTask<Result<TState, WorkflowError>> RunAsync<TState>(
        this Workflow<TState> workflow,
        TState initialState)
        => workflow.ExecuteAsync(initialState, TestContext.Current.CancellationToken);
}
