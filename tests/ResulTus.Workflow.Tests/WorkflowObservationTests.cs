// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow.Tests;

/// <summary>Optional observation reports structure and preserves workflow behavior.</summary>
public sealed class WorkflowObservationTests
{
    /// <summary>GIVEN reused nodes and branches WHEN observed THEN stable paths follow actual nested execution.</summary>
    [Fact]
    public async Task ReusedNodesAndBranches_ShouldReportStablePathsAndOrder()
    {
        var reusable = WorkflowBuilder<int>.Create().Then(s => Result<int>.Success(s + 1)).Build();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenWorkflow(reusable)
            .Branch(_ => false, b => b.Then(_ => throw new InvalidOperationException("unreachable")),
                b => b.ThenWorkflow(reusable).Then(async (s, _) => { await Task.Yield(); return Result<int>.Success(s + 1); }))
            .When(_ => false, b => b.Then(_ => throw new InvalidOperationException("unreachable")))
            .ThenWorkflow(reusable)
            .Build();
        var events = new List<string>();
        var result = await workflow.ExecuteObservedAsync(0, e => events.Add(Format(e)), TestContext.Current.CancellationToken);

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(4);
        events.Should().Equal(
            "workflow:Workflow:Started", "0:Step:Started", "0:Step:Succeeded",
            "1:Branch:Started", "1/false/0:Step:Started", "1/false/0:Step:Succeeded",
            "1/false/1:Step:Started", "1/false/1:Step:Succeeded", "1:Branch:Succeeded",
            "2:Branch:Started", "2:Branch:Succeeded", "3:Step:Started", "3:Step:Succeeded",
            "workflow:Workflow:Succeeded");

        var repeated = new List<string>();
        await workflow.ExecuteObservedAsync(42, e => repeated.Add(Format(e)), TestContext.Current.CancellationToken);
        repeated.Should().Equal(events);
    }

    /// <summary>GIVEN a failure inside a nested sequence WHEN cleanup succeeds THEN recovery follows reverse compensation.</summary>
    [Fact]
    public async Task NestedResultFailure_ShouldReportReverseRollbackAndRecovery()
    {
        var inner = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 2), _ => Result.Success())
            .Then(_ => Result<int>.Failure(Error.Failure("STEP")))
            .Build();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 1), _ => Result.Success())
            .When(_ => true, b => b.ThenWorkflow(inner))
            .Then(_ => throw new InvalidOperationException("unreachable"))
            .Recover((s, _) => Result<int>.Success(s))
            .Build();
        var events = new List<string>();
        var result = await workflow.ExecuteObservedAsync(0, e => events.Add(Format(e)), TestContext.Current.CancellationToken);

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(3);
        events.Should().Equal(
            "workflow:Workflow:Started", "0:Step:Started", "0:Step:Succeeded",
            "1:Branch:Started", "1/true/0:Step:Started", "1/true/0:Step:Succeeded",
            "1/true/1:Step:Started", "1/true/1:Step:Failed", "1:Branch:Failed",
            "1/true/0:Compensation:Started", "1/true/0:Compensation:Succeeded",
            "0:Compensation:Started", "0:Compensation:Succeeded",
            "recovery:Recovery:Started", "recovery:Recovery:Succeeded", "workflow:Workflow:Succeeded");
    }

    /// <summary>GIVEN compensation failure WHEN observed THEN the original error and rollback errors are preserved.</summary>
    [Fact]
    public async Task CompensationFailure_ShouldSuppressRecoveryAndReportFailure()
    {
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s), _ => Result.Failure(Error.Failure("UNDO")))
            .Then(_ => Result<int>.Failure(Error.Failure("STEP")))
            .Recover((_, _) => throw new InvalidOperationException("unreachable"))
            .Build();
        var events = new List<string>();
        var result = await workflow.ExecuteObservedAsync(0, e => events.Add(Format(e)), TestContext.Current.CancellationToken);
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("STEP"));
        error.CompensationErrors.Should().Equal(Error.Failure("UNDO"));
        events.TakeLast(3).Should().Equal("0:Compensation:Started", "0:Compensation:Failed", "workflow:Workflow:Failed");
    }

    /// <summary>GIVEN a compensation or recovery exception WHEN observed THEN the original exception propagates.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TerminalFault_ShouldRethrowAndReportOnlyStartedOperations(bool compensation)
    {
        var original = new InvalidOperationException("private message");
        var builder = WorkflowBuilder<int>.Create();
        if (compensation)
            builder.ThenCompensated(s => Result<int>.Success(s), _ => throw original);
        builder.Then(_ => Result<int>.Failure(Error.Failure("STEP")))
            .Recover((_, _) => throw original);
        var events = new List<string>();
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await builder.Build().ExecuteObservedAsync(0, e => events.Add(Format(e)), TestContext.Current.CancellationToken);
        });

        thrown.Should().BeSameAs(original);
        events.TakeLast(2).Should().Equal(
            compensation ? "0:Compensation:Faulted" : "recovery:Recovery:Faulted",
            "workflow:Workflow:Faulted");
        events.Should().NotContain(e => e.Contains("private", StringComparison.Ordinal));
    }

    /// <summary>GIVEN a recovery failure WHEN observed THEN the recovery error is returned.</summary>
    [Fact]
    public async Task RecoveryFailure_ShouldReturnRecoveryError()
    {
        var workflow = WorkflowBuilder<int>.Create().Then(_ => Result<int>.Failure(Error.Failure("STEP")))
            .Recover((_, _) => Result<int>.Failure(Error.Failure("RECOVERY"))).Build();
        var events = new List<string>();
        var result = await workflow.ExecuteObservedAsync(0, e => events.Add(Format(e)), TestContext.Current.CancellationToken);
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("RECOVERY"));
        events.TakeLast(2).Should().Equal("recovery:Recovery:Failed", "workflow:Workflow:Failed");
    }

    /// <summary>GIVEN exceptional cleanup WHEN the nested step cancels THEN cancellation and reverse cleanup are observed.</summary>
    [Fact]
    public async Task ExceptionalCancellation_ShouldPreserveTokenAndObserveCompensationFaults()
    {
        using var source = new CancellationTokenSource();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s + 1), _ => Result.Success())
            .When(_ => true, b => b
                .ThenCompensated(s => Result<int>.Success(s + 1), _ => throw new InvalidOperationException("cleanup"))
                .Then((_, token) => { source.Cancel(); token.ThrowIfCancellationRequested(); return Task.FromResult(Result<int>.Success(0)); }))
            .CompensateOnExceptionalTermination(TimeSpan.FromMinutes(1))
            .Build();
        var events = new List<string>();
        var thrown = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await workflow.ExecuteObservedAsync(0, e => events.Add(Format(e)), source.Token);
        });

        thrown.CancellationToken.Should().Be(source.Token);
        events.TakeLast(7).Should().Equal(
            "1/true/1:Step:Cancelled", "1:Branch:Cancelled",
            "1/true/0:Compensation:Started", "1/true/0:Compensation:Faulted",
            "0:Compensation:Started", "0:Compensation:Succeeded", "workflow:Workflow:Cancelled");
    }

    /// <summary>GIVEN a cancellation in ordinary rollback WHEN observed THEN rollback cancellation propagates unchanged.</summary>
    [Fact]
    public async Task OrdinaryCompensationCancellation_ShouldReportCancellationAndSkipRecovery()
    {
        var original = new OperationCanceledException("rollback");
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s), _ => throw original)
            .Then(_ => Result<int>.Failure(Error.Failure("STEP")))
            .Recover((_, _) => throw new InvalidOperationException("unreachable"))
            .Build();
        var events = new List<string>();
        var thrown = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await workflow.ExecuteObservedAsync(0, e => events.Add(Format(e)), TestContext.Current.CancellationToken);
        });
        thrown.Should().BeSameAs(original);
        events.TakeLast(2).Should().Equal("0:Compensation:Cancelled", "workflow:Workflow:Cancelled");
    }

    /// <summary>GIVEN failed result and observer faults WHEN executing THEN the primary error stays intact.</summary>
    [Fact]
    public async Task ObserverFaults_ShouldNotChangeReturnedError()
    {
        var workflow = WorkflowBuilder<int>.Create().Then(_ => Result<int>.Failure(Error.Failure("STEP"))).Build();
        var result = await workflow.ExecuteObservedAsync(0, _ => throw new InvalidOperationException("observer"),
            TestContext.Current.CancellationToken);
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("STEP"));
    }

    /// <summary>GIVEN observer faults WHEN executing THEN neither result nor actual cancellation changes.</summary>
    [Fact]
    public async Task ObserverFaults_ShouldNotChangeSuccessOrCancellation()
    {
        var workflow = WorkflowBuilder<int>.Create().Then(s => Result<int>.Success(s + 1)).Build();
        var calls = 0;
        var result = await workflow.ExecuteObservedAsync(41, _ =>
        {
            calls++;
            throw new OperationCanceledException("observer only");
        }, TestContext.Current.CancellationToken);
        result.TryGetValue(out var state).Should().BeTrue();
        state.Should().Be(42);
        calls.Should().Be(4);

        using var source = new CancellationTokenSource();
        source.Cancel();
        var events = new List<string>();
        var thrown = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await workflow.ExecuteObservedAsync(0, e =>
            {
                events.Add(Format(e));
                throw new InvalidOperationException("observer only");
            }, source.Token);
        });
        thrown.CancellationToken.Should().Be(source.Token);
        events.Should().Equal("workflow:Workflow:Started", "workflow:Workflow:Cancelled");
        Action absent = () => workflow.ExecuteObservedAsync(0, null!, TestContext.Current.CancellationToken);
        absent.Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN observed and unobserved overlapping calls WHEN executed THEN metadata is isolated per invocation.</summary>
    [Fact]
    public async Task ConcurrentCalls_ShouldNotShareObservationState()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(s => Result<int>.Success(s), _ => Result.Success())
            .Then(async (s, _) => { await gate.Task; return s == 0 ? Result<int>.Failure(Error.Failure("STEP")) : Result<int>.Success(s); })
            .Build();
        var firstEvents = new List<string>();
        var secondEvents = new List<string>();
        var token = TestContext.Current.CancellationToken;
        var first = workflow.ExecuteObservedAsync(0, e => firstEvents.Add(Format(e)), token).AsTask();
        var second = workflow.ExecuteObservedAsync(1, e => secondEvents.Add(Format(e)), token).AsTask();
        var plain = workflow.ExecuteAsync(2, token).AsTask();
        gate.SetResult();
        var results = await Task.WhenAll(first, second, plain);

        results.Select(r => r.IsSuccess).Should().Equal(false, true, true);
        firstEvents.TakeLast(3).Should().Equal("0:Compensation:Started", "0:Compensation:Succeeded", "workflow:Workflow:Failed");
        secondEvents.TakeLast(2).Should().Equal("1:Step:Succeeded", "workflow:Workflow:Succeeded");
        secondEvents.Should().NotContain(e => e.Contains("Compensation", StringComparison.Ordinal));
    }

    /// <summary>GIVEN no observer WHEN executing more synchronous nodes THEN no per-node observation allocation occurs.</summary>
    [Fact]
    public async Task DisabledObservation_ShouldNotAllocatePerForwardNode()
    {
        var empty = WorkflowBuilder<int>.Create().Build();
        var builder = WorkflowBuilder<int>.Create();
        for (var index = 0; index < 32; index++)
            builder.Then(static state => Result<int>.Success(state + 1));
        var many = builder.Build();
        var token = TestContext.Current.CancellationToken;

        static async Task<long> Measure(Workflow<int> workflow, CancellationToken token)
        {
            for (var index = 0; index < 100; index++)
                _ = await workflow.ExecuteAsync(0, token);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var index = 0; index < 100; index++)
                _ = await workflow.ExecuteAsync(0, token);
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        (await Measure(many, token)).Should().Be(await Measure(empty, token));
    }

    private static string Format(WorkflowObservation observation)
        => $"{observation.Path}:{observation.Operation}:{observation.Kind}";
}
