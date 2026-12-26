// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow.Tests;

/// <summary>Reusable same-state sequences participate in the enclosing execution.</summary>
public class WorkflowCompositionTests
{
    /// <summary>GIVEN a built sequence WHEN reused in two positions THEN it stays immutable and runs in order.</summary>
    [Fact]
    public async Task ReusedWorkflow_ShouldSnapshotAndRunTwice()
    {
        var builder = WorkflowBuilder<int>.Create().Then(s => Result<int>.Success(s + 1));
        var reusable = builder.Build();
        builder.Then(s => Result<int>.Success(s + 100));
        var outer = WorkflowBuilder<int>.Create().ThenWorkflow(reusable);
        var snapshot = outer.ThenWorkflow(reusable).Build();
        outer.Then(s => Result<int>.Success(s + 1000));

        var result = await snapshot.RunAsync(10);
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(12);
        var direct = await reusable.RunAsync(10);
        direct.TryGetValue(out var directValue).Should().BeTrue();
        directValue.Should().Be(11);
    }

    /// <summary>GIVEN a nested reusable sequence WHEN it fails THEN rollback uses the same stack and recovery runs once.</summary>
    [Fact]
    public async Task InternalFailure_ShouldUnwindInnerAndOuterOnceThenRecover()
    {
        var events = new List<string>();
        var reusable = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 2), s =>
            {
                events.Add($"inner@{s}");
                return Result.Success();
            })
            .Then(_ => Result<int>.Failure(Error.Failure("INNER")))
            .Then(_ => throw new InvalidOperationException("unreachable"))
            .Build();
        var outer = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 1), s =>
            {
                events.Add($"outer@{s}");
                return Result.Success();
            })
            .When(_ => true, b => b.ThenWorkflow(reusable))
            .Then(_ => throw new InvalidOperationException("unreachable"))
            .Recover((state, error) =>
            {
                events.Add($"recover@{state}:{error.Code}");
                return Result<int>.Success(state);
            })
            .Build();

        var result = await outer.RunAsync(0);
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(3);
        events.Should().Equal("inner@3", "outer@3", "recover@3:INNER");
    }

    /// <summary>GIVEN two occurrences WHEN a later step fails THEN both compensations run in reverse order exactly once.</summary>
    [Fact]
    public async Task ExternalFailure_ShouldUnwindBothOccurrencesAndReportErrors()
    {
        var events = new List<string>();
        var reusable = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 1), s =>
            {
                events.Add($"inner@{s}");
                return Result.Failure(Error.Failure("COMP"));
            })
            .Build();
        var outer = WorkflowBuilder<int>.Create()
            .ThenWorkflow(reusable)
            .ThenCompensated(s => Result<int>.Success(s + 1), s =>
            {
                events.Add($"middle@{s}");
                return Result.Success();
            })
            .ThenWorkflow(reusable)
            .Then(_ => Result<int>.Failure(Error.Failure("OUTER")))
            .Recover((_, _) => throw new InvalidOperationException("recovery skipped"))
            .Build();

        var result = await outer.RunAsync(0);
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("OUTER"));
        error.CompensationErrors.Should().Equal(Error.Failure("COMP"), Error.Failure("COMP"));
        events.Should().Equal("inner@3", "middle@3", "inner@3");
    }

    /// <summary>GIVEN a nested sequence WHEN the caller cancels THEN exceptional rollback sees the latest completed state.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancellation_ShouldRespectEnclosingExceptionalPolicy(bool exceptional)
    {
        using var source = new CancellationTokenSource();
        var events = new List<int>();
        var reusable = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 1), s =>
            {
                events.Add(s);
                return Result.Success();
            })
            .Then((s, token) =>
            {
                token.Should().Be(source.Token);
                source.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.FromResult(Result<int>.Success(s));
            })
            .Build();
        var builder = WorkflowBuilder<int>.Create().When(_ => true, b => b.ThenWorkflow(reusable));
        if (exceptional)
            builder.CompensateOnExceptionalTermination(TimeSpan.FromSeconds(1));

        await FluentActions.Awaiting(async () => await builder.Build().ExecuteAsync(4, source.Token))
            .Should().ThrowAsync<OperationCanceledException>();
        if (exceptional)
            events.Should().Equal(5);
        else
            events.Should().BeEmpty();
    }

    /// <summary>GIVEN inner terminal policies WHEN composing THEN reject them before execution.</summary>
    [Fact]
    public void Composition_ShouldRejectNullAndInnerExecutionPolicies()
    {
        var builder = WorkflowBuilder<int>.Create();
        var recovered = WorkflowBuilder<int>.Create().Recover((s, _) => Result<int>.Success(s)).Build();
        var exceptional = WorkflowBuilder<int>.Create()
            .CompensateOnExceptionalTermination(TimeSpan.FromSeconds(1)).Build();

        FluentActions.Invoking(() => builder.ThenWorkflow(null!))
            .Should().Throw<ArgumentNullException>().WithParameterName("workflow");
        FluentActions.Invoking(() => builder.ThenWorkflow(recovered))
            .Should().Throw<ArgumentException>().WithParameterName("workflow");
        FluentActions.Invoking(() => builder.ThenWorkflow(exceptional))
            .Should().Throw<ArgumentException>().WithParameterName("workflow");
        FluentActions.Invoking(() => builder.When(_ => true, b => b.ThenWorkflow(recovered)))
            .Should().Throw<ArgumentException>().WithParameterName("workflow");
    }
}
