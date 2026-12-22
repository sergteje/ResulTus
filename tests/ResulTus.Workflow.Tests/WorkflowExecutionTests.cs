// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Workflow.Tests;

/// <summary>Sequential execution, state propagation, short-circuit, exceptions and isolation.</summary>
public class WorkflowExecutionTests
{
    /// <summary>GIVEN an empty workflow WHEN executed THEN it succeeds with the initial state.</summary>
    [Fact]
    public async Task EmptyWorkflow_ShouldSucceedWithInitialState()
    {
        var workflow = WorkflowBuilder<string>.Create().Build();

        var result = await workflow.RunAsync("start");

        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var state).Should().BeTrue();
        state.Should().Be("start");
    }

    /// <summary>GIVEN synchronous steps WHEN executed THEN they run in order and propagate the state.</summary>
    [Fact]
    public async Task SyncSteps_ShouldRunInOrderAndPropagateState()
    {
        var log = new List<string>();
        var workflow = WorkflowBuilder<int>.Create()
            .Then(s =>
            {
                log.Add($"a:{s}");
                return Result<int>.Success(s + 1);
            })
            .Then(s =>
            {
                log.Add($"b:{s}");
                return Result<int>.Success(s * 10);
            })
            .Build();

        var result = await workflow.RunAsync(1);

        log.Should().Equal("a:1", "b:2");
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(20);
    }

    /// <summary>GIVEN asynchronous steps WHEN executed THEN they run in order, propagate state and receive the token.</summary>
    [Fact]
    public async Task AsyncSteps_ShouldRunInOrderAndReceiveTheCancellationToken()
    {
        using var source = new CancellationTokenSource();
        var seenTokens = new List<CancellationToken>();
        var workflow = WorkflowBuilder<string>.Create()
            .Then(async (state, token) =>
            {
                seenTokens.Add(token);
                await Task.Yield();
                return Result<string>.Success(state + ":a");
            })
            .Then(async (state, token) =>
            {
                seenTokens.Add(token);
                await Task.Yield();
                return Result<string>.Success(state + ":b");
            })
            .Build();

        var result = await workflow.ExecuteAsync("seed", source.Token);

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be("seed:a:b");
        seenTokens.Should().Equal(source.Token, source.Token);
    }

    /// <summary>GIVEN a failing step WHEN executed THEN later steps do not run and the primary error is returned.</summary>
    [Fact]
    public async Task Failure_ShouldShortCircuitRemainingSteps()
    {
        var executed = new List<int>();
        var workflow = WorkflowBuilder<int>.Create()
            .Then(s =>
            {
                executed.Add(1);
                return Result<int>.Success(s + 1);
            })
            .Then((s, _) =>
            {
                executed.Add(2);
                return Task.FromResult(Result<int>.Failure(Error.Validation("STOP")));
            })
            .Then(s =>
            {
                executed.Add(3);
                return Result<int>.Success(s + 3);
            })
            .Build();

        var result = await workflow.RunAsync(0);

        executed.Should().Equal(1, 2);
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Should().NotBeNull();
        error!.Error.Should().Be(Error.Validation("STOP"));
        error.HasCompensationErrors.Should().BeFalse();
    }

    /// <summary>GIVEN a throwing step WHEN executed THEN the exception propagates and no compensation runs.</summary>
    [Fact]
    public async Task StepException_ShouldPropagateWithoutRunningCompensations()
    {
        var compensated = false;
        var afterRan = false;
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(
                s => Result<int>.Success(s + 1),
                _ =>
                {
                    compensated = true;
                    return Result.Success();
                })
            .Then(_ => throw new InvalidOperationException("step boom"))
            .Then(s =>
            {
                afterRan = true;
                return Result<int>.Success(s);
            })
            .Build();

        await FluentActions.Awaiting(async () => await workflow.RunAsync(0))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("step boom");
        compensated.Should().BeFalse();
        afterRan.Should().BeFalse();
    }

    /// <summary>GIVEN an asynchronous step throwing a cancellation exception WHEN executed THEN it propagates without compensation.</summary>
    [Fact]
    public async Task StepCancellation_ShouldPropagateWithoutRunningCompensations()
    {
        var compensated = false;
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(
                s => Result<int>.Success(s + 1),
                _ =>
                {
                    compensated = true;
                    return Result.Success();
                })
            .Then((_, _) => throw new OperationCanceledException("step canceled"))
            .Build();

        await FluentActions.Awaiting(async () => await workflow.RunAsync(0))
            .Should().ThrowAsync<OperationCanceledException>().WithMessage("step canceled");
        compensated.Should().BeFalse();
    }

    /// <summary>GIVEN an already canceled token WHEN executed THEN no step runs and cancellation propagates.</summary>
    [Fact]
    public async Task PreCanceledToken_ShouldPropagateWithoutRunningSteps()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var ran = false;
        var workflow = WorkflowBuilder<int>.Create()
            .Then(s =>
            {
                ran = true;
                return Result<int>.Success(s);
            })
            .Build();

        await FluentActions.Awaiting(async () => await workflow.ExecuteAsync(0, source.Token))
            .Should().ThrowAsync<OperationCanceledException>();
        ran.Should().BeFalse();
    }

    /// <summary>GIVEN a token canceled by an earlier step WHEN the next step starts THEN cancellation propagates without compensation.</summary>
    [Fact]
    public async Task CancellationBetweenSteps_ShouldStopWithoutRunningCompensations()
    {
        using var source = new CancellationTokenSource();
        var secondRan = false;
        var compensated = false;
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(
                (s, _) =>
                {
                    source.Cancel();
                    return Task.FromResult(Result<int>.Success(s + 1));
                },
                (_, _) =>
                {
                    compensated = true;
                    return Task.FromResult(Result.Success());
                })
            .Then(s =>
            {
                secondRan = true;
                return Result<int>.Success(s);
            })
            .Build();

        await FluentActions.Awaiting(async () => await workflow.ExecuteAsync(0, source.Token))
            .Should().ThrowAsync<OperationCanceledException>();
        secondRan.Should().BeFalse();
        compensated.Should().BeFalse();
    }

    /// <summary>GIVEN concurrent executions of one built workflow WHEN each fails or succeeds THEN each keeps its own compensations.</summary>
    [Fact]
    public async Task ExecuteAsync_ShouldKeepCompensationsPerExecution()
    {
        var compensations = new List<int>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(
                s => Result<int>.Success(s + 1),
                s =>
                {
                    lock (compensations)
                    {
                        compensations.Add(s);
                    }

                    return Result.Success();
                })
            .Then(async (s, _) =>
            {
                await gate.Task;
                return s == 2
                    ? Result<int>.Failure(Error.Failure("FAIL"))
                    : Result<int>.Success(s);
            })
            .Build();

        var failing = workflow.RunAsync(1).AsTask();
        var passing = workflow.RunAsync(10).AsTask();
        gate.SetResult();
        var results = await Task.WhenAll(failing, passing);

        results[0].IsFailure.Should().BeTrue();
        results[1].IsSuccess.Should().BeTrue();
        results[1].TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(11);
        compensations.Should().Equal(2);
    }
}
