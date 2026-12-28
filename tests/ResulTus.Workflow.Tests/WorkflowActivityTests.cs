// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;

namespace ResulTus.Workflow.Tests;

/// <summary>Ambient activity correlation is an explicit, metadata-only execution route.</summary>
public sealed class WorkflowActivityTests
{
    /// <summary>GIVEN a recorded parent WHEN a workflow executes THEN it adds bounded events to that parent.</summary>
    [Fact]
    public async Task RecordedParent_ShouldReceiveMetadataOnlyEvents()
    {
        using var parent = new Activity("workflow-test").Start();
        parent.IsAllDataRequested = true;
        Activity? child = null;
        var workflow = WorkflowBuilder<string>.Create()
            .Then(state =>
            {
                child = new Activity("child").Start();
                return Result<string>.Success(state);
            })
            .Then(_ => Result<string>.Failure(Error.Failure("PRIVATE_ERROR")))
            .Build();

        try
        {
            var result = await workflow.ExecuteWithActivityAsync("PRIVATE_STATE", TestContext.Current.CancellationToken);
            result.TryGetError(out var error).Should().BeTrue();
            error!.Error.Should().Be(Error.Failure("PRIVATE_ERROR"));

            child.Should().NotBeNull();
            child!.Events.Should().BeEmpty();
            var events = parent.Events.ToArray();
            events.Should().HaveCount(6);
            events.Select(e => e.Name).Should().OnlyContain(name => name == "resultus.workflow.operation");
            events.Select(e => e.Tags.Single(t => t.Key == "resultus.workflow.kind").Value)
                .Should().Equal("Started", "Started", "Succeeded", "Started", "Failed", "Failed");
            events.Select(e => e.Tags.Single(t => t.Key == "resultus.workflow.path").Value)
                .Should().Equal("workflow", "0", "0", "1", "1", "workflow");
            foreach (var e in events)
            {
                e.Tags.Select(t => t.Key).Should().Equal(
                    "resultus.workflow.operation", "resultus.workflow.kind", "resultus.workflow.path");
                e.Tags.Should().NotContain(t => t.Value!.ToString()!.Contains("PRIVATE", StringComparison.Ordinal));
            }

            parent.TagObjects.Should().BeEmpty();
            parent.Duration.Should().Be(TimeSpan.Zero);
        }
        finally
        {
            child?.Dispose();
        }
    }

    /// <summary>GIVEN deeply nested structure WHEN observed THEN oversized paths are replaced with a bounded marker.</summary>
    [Fact]
    public async Task DeeplyNestedWorkflow_ShouldBoundPathAndTagKeys()
    {
        using var parent = new Activity("deep-workflow-test").Start();
        parent.IsAllDataRequested = true;
        var workflow = WorkflowBuilder<int>.Create().Then(s => Result<int>.Success(s)).Build();
        for (var index = 0; index < 35; index++)
        {
            var inner = workflow;
            workflow = WorkflowBuilder<int>.Create().When(_ => true, b => b.ThenWorkflow(inner)).Build();
        }

        var result = await workflow.ExecuteWithActivityAsync(1, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        var paths = parent.Events.Select(e => (string)e.Tags.Single(t => t.Key == "resultus.workflow.path").Value!).ToArray();
        paths.Should().Contain("overflow");
        paths.Should().OnlyContain(p => p.Length <= 128);
        parent.Events.Should().OnlyContain(e => e.Tags.Count() == 3);
    }

    /// <summary>GIVEN no recorded ambient activity WHEN requested THEN the ordinary route remains allocation-equivalent.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisabledActivityObservation_ShouldKeepOrdinaryAllocations(bool propagationOnly)
    {
        var previous = Activity.Current;
        Activity.Current = null;
        using var source = new ActivitySource("ResulTus.Workflow.Tests.NoRecording");
        using var listener = new ActivityListener
        {
            ShouldListenTo = activitySource => activitySource == source,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.PropagationData
        };
        if (propagationOnly)
            ActivitySource.AddActivityListener(listener);
        using var activity = source.StartActivity("workflow");
        try
        {
            if (propagationOnly)
            {
                activity.Should().NotBeNull();
                activity!.IsAllDataRequested.Should().BeFalse();
            }
            else
            {
                activity.Should().BeNull();
                Activity.Current.Should().BeNull();
            }

            var workflow = WorkflowBuilder<int>.Create().Then(s => Result<int>.Success(s + 1)).Build();
            var token = TestContext.Current.CancellationToken;
            static async Task<long> Measure(Workflow<int> workflow, CancellationToken token, bool observed)
            {
                for (var index = 0; index < 100; index++)
                    _ = await (observed ? workflow.ExecuteWithActivityAsync(0, token) : workflow.ExecuteAsync(0, token));
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (var index = 0; index < 100; index++)
                    _ = await (observed ? workflow.ExecuteWithActivityAsync(0, token) : workflow.ExecuteAsync(0, token));
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }

            (await Measure(workflow, token, true)).Should().Be(await Measure(workflow, token, false));
            if (activity is not null)
                activity.Events.Should().BeEmpty();
        }
        finally
        {
            activity?.Stop();
            Activity.Current = previous;
        }
    }

    /// <summary>GIVEN a canceled caller WHEN correlated THEN the activity receives cancellation but the token is preserved.</summary>
    [Fact]
    public async Task Cancellation_ShouldBeObservedAndRethrown()
    {
        using var parent = new Activity("cancellation-test").Start();
        parent.IsAllDataRequested = true;
        using var source = new CancellationTokenSource();
        var workflow = WorkflowBuilder<int>.Create()
            .Then((s, token) => { source.Cancel(); token.ThrowIfCancellationRequested(); return Task.FromResult(Result<int>.Success(s)); })
            .Build();

        var thrown = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await workflow.ExecuteWithActivityAsync(0, source.Token);
        });

        thrown.CancellationToken.Should().Be(source.Token);
        parent.Events.Select(e => e.Tags.Single(t => t.Key == "resultus.workflow.kind").Value)
            .Should().Equal("Started", "Started", "Cancelled", "Cancelled");
        parent.Duration.Should().Be(TimeSpan.Zero);
    }
}
