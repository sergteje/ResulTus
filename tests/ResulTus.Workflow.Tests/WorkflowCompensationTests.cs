// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Workflow.Tests;

/// <summary>Compensation order, failure collection, recovery and error reporting.</summary>
public class WorkflowCompensationTests
{
    /// <summary>GIVEN succeeded compensated steps WHEN a later step fails THEN compensations run in reverse order with the last successful state.</summary>
    [Fact]
    public async Task Compensation_ShouldRunInReverseOrderWithLastSuccessfulState()
    {
        var log = new List<string>();
        var seenStates = new List<int>();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(
                s =>
                {
                    log.Add($"step1@{s}");
                    return Result<int>.Success(s + 1);
                },
                s =>
                {
                    log.Add($"comp1@{s}");
                    seenStates.Add(s);
                    return Result.Success();
                })
            .ThenCompensated(
                s =>
                {
                    log.Add($"step2@{s}");
                    return Result<int>.Success(s * 10);
                },
                s =>
                {
                    log.Add($"comp2@{s}");
                    seenStates.Add(s);
                    return Result.Success();
                })
            .ThenCompensated(
                s =>
                {
                    log.Add($"step3@{s}");
                    return Result<int>.Failure(Error.Failure("FAIL"));
                },
                s =>
                {
                    log.Add($"comp3@{s}");
                    return Result.Success();
                })
            .ThenCompensated(
                s =>
                {
                    log.Add($"step4@{s}");
                    return Result<int>.Success(s + 1000);
                },
                s =>
                {
                    log.Add($"comp4@{s}");
                    return Result.Success();
                })
            .Build();

        var result = await workflow.RunAsync(2);

        log.Should().Equal("step1@2", "step2@3", "step3@30", "comp2@30", "comp1@30");
        seenStates.Should().Equal(30, 30);
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("FAIL"));
        error.HasCompensationErrors.Should().BeFalse();
    }

    /// <summary>GIVEN compensations that fail WHEN unwinding THEN all are attempted and failures are collected in execution order.</summary>
    [Fact]
    public async Task CompensationFailures_ShouldCollectEveryAttemptInExecutionOrder()
    {
        var attempted = new List<string>();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(
                s => Result<int>.Success(s + 1),
                _ =>
                {
                    attempted.Add("comp1");
                    return Result.Failure(Error.Failure("C1"));
                })
            .ThenCompensated(
                s => Result<int>.Success(s + 1),
                _ =>
                {
                    attempted.Add("comp2");
                    return Result.Failure(Error.Failure("C2"));
                })
            .ThenCompensated(
                s => Result<int>.Success(s + 1),
                _ =>
                {
                    attempted.Add("comp3");
                    return Result.Success();
                })
            .Then(_ => Result<int>.Failure(Error.Failure("PRIMARY")))
            .Build();

        var result = await workflow.RunAsync(0);

        attempted.Should().Equal("comp3", "comp2", "comp1");
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("PRIMARY"));
        error.HasCompensationErrors.Should().BeTrue();
        error.CompensationErrors.Should().Equal(Error.Failure("C2"), Error.Failure("C1"));
    }

    /// <summary>GIVEN an asynchronous compensated step WHEN a later step fails THEN the compensation runs with the token and its failure is reported.</summary>
    [Fact]
    public async Task AsyncCompensation_ShouldRunWithTheTokenAndReportFailure()
    {
        using var source = new CancellationTokenSource();
        var seenToken = default(CancellationToken);
        var workflow = WorkflowBuilder<string>.Create()
            .ThenCompensated(
                (state, _) => Task.FromResult(Result<string>.Success(state + ":a")),
                async (_, token) =>
                {
                    seenToken = token;
                    await Task.Yield();
                    return Result.Failure(Error.Failure("COMP_FAILED"));
                })
            .Then((_, _) => Task.FromResult(Result<string>.Failure(Error.Failure("PRIMARY"))))
            .Build();

        var result = await workflow.ExecuteAsync("seed", source.Token);

        seenToken.Should().Be(source.Token);
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("PRIMARY"));
        error.CompensationErrors.Should().Equal(Error.Failure("COMP_FAILED"));
    }

    /// <summary>GIVEN a throwing compensation WHEN the workflow unwinds THEN the exception propagates.</summary>
    [Fact]
    public async Task CompensationException_ShouldPropagate()
    {
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(
                s => Result<int>.Success(s + 1),
                _ => throw new InvalidOperationException("comp boom"))
            .Then(_ => Result<int>.Failure(Error.Failure("PRIMARY")))
            .Build();

        await FluentActions.Awaiting(async () => await workflow.RunAsync(0))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("comp boom");
    }

    /// <summary>GIVEN a failed workflow with a recovery handler WHEN no compensation failed THEN recovery receives the last state and returns its success.</summary>
    [Fact]
    public async Task Recovery_ShouldReturnTheRecoveredState()
    {
        var calls = 0;
        var receivedState = string.Empty;
        Error receivedError = default;
        var workflow = WorkflowBuilder<string>.Create()
            .Then(state => Result<string>.Success(state + ":a"))
            .Then(state => Result<string>.Success(state + ":b"))
            .Then(_ => Result<string>.Failure(Error.Failure("PRIMARY")))
            .Recover((state, error) =>
            {
                calls++;
                receivedState = state;
                receivedError = error;
                return Result<string>.Success(state + ":recovered");
            })
            .Build();

        var result = await workflow.RunAsync("seed");

        calls.Should().Be(1);
        receivedState.Should().Be("seed:a:b");
        receivedError.Should().Be(Error.Failure("PRIMARY"));
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be("seed:a:b:recovered");
    }

    /// <summary>GIVEN a failed workflow with an asynchronous recovery handler WHEN executed THEN the handler receives the token and returns the state.</summary>
    [Fact]
    public async Task AsyncRecovery_ShouldReturnTheRecoveredState()
    {
        using var source = new CancellationTokenSource();
        var seenToken = default(CancellationToken);
        var workflow = WorkflowBuilder<int>.Create()
            .Then(_ => Result<int>.Failure(Error.Failure("P")))
            .Recover(async (state, error, token) =>
            {
                seenToken = token;
                await Task.Yield();
                return Result<int>.Success(state + error.Code.Length);
            })
            .Build();

        var result = await workflow.ExecuteAsync(5, source.Token);

        seenToken.Should().Be(source.Token);
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(6);
    }

    /// <summary>GIVEN compensations and recovery WHEN a step fails THEN compensations run before recovery sees the last state.</summary>
    [Fact]
    public async Task Recovery_ShouldRunAfterCompensations()
    {
        var events = new List<string>();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(
                s => Result<int>.Success(s + 1),
                s =>
                {
                    events.Add($"comp@{s}");
                    return Result.Success();
                })
            .Then(_ => Result<int>.Failure(Error.Failure("PRIMARY")))
            .Recover((state, error) =>
            {
                events.Add($"recover@{state}:{error.Code}");
                return Result<int>.Success(state);
            })
            .Build();

        var result = await workflow.RunAsync(1);

        events.Should().Equal("comp@2", "recover@2:PRIMARY");
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(2);
    }

    /// <summary>GIVEN a failed compensation WHEN the workflow fails THEN recovery is skipped and the compensation error is reported.</summary>
    [Fact]
    public async Task Recovery_ShouldBeSkippedWhenACompensationFailed()
    {
        var recoveryCalled = false;
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(
                s => Result<int>.Success(s + 1),
                _ => Result.Failure(Error.Failure("COMP")))
            .Then(_ => Result<int>.Failure(Error.Failure("PRIMARY")))
            .Recover((_, _) =>
            {
                recoveryCalled = true;
                return Result<int>.Success(0);
            })
            .Build();

        var result = await workflow.RunAsync(0);

        recoveryCalled.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("PRIMARY"));
        error.CompensationErrors.Should().Equal(Error.Failure("COMP"));
    }

    /// <summary>GIVEN a failing recovery handler WHEN executed THEN the failure carries the recovery error with no compensations.</summary>
    [Fact]
    public async Task RecoveryFailure_ShouldCarryTheRecoveryError()
    {
        var workflow = WorkflowBuilder<int>.Create()
            .Then(_ => Result<int>.Failure(Error.Failure("PRIMARY")))
            .Recover((_, _) => Result<int>.Failure(Error.Failure("RECOVERY")))
            .Build();

        var result = await workflow.RunAsync(0);

        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("RECOVERY"));
        error.HasCompensationErrors.Should().BeFalse();
    }

    /// <summary>GIVEN a successful workflow WHEN it completes THEN the recovery handler is not invoked.</summary>
    [Fact]
    public async Task Recovery_ShouldNotRunOnSuccess()
    {
        var recoveryCalled = false;
        var workflow = WorkflowBuilder<int>.Create()
            .Then(s => Result<int>.Success(s + 1))
            .Recover((s, _) =>
            {
                recoveryCalled = true;
                return Result<int>.Success(99);
            })
            .Build();

        var result = await workflow.RunAsync(1);

        recoveryCalled.Should().BeFalse();
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(2);
    }
}
