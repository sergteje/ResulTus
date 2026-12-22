// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Workflow.Tests;

/// <summary>Conditional steps, branching, nesting and compensations inside branches.</summary>
public class WorkflowBranchingTests
{
    /// <summary>GIVEN a <c>When</c> whose predicate accepts the state WHEN executed THEN the branch runs in sequence.</summary>
    [Fact]
    public async Task When_ShouldRunTheBranchOnlyWhenThePredicateAccepts()
    {
        var executed = new List<string>();
        var workflow = WorkflowBuilder<int>.Create()
            .Then(s =>
            {
                executed.Add("before");
                return Result<int>.Success(s + 1);
            })
            .When(s => s == 1, branch => branch.Then(s =>
            {
                executed.Add("branch");
                return Result<int>.Success(s + 10);
            }))
            .Then(s =>
            {
                executed.Add("after");
                return Result<int>.Success(s + 100);
            })
            .Build();

        var result = await workflow.RunAsync(0);

        executed.Should().Equal("before", "branch", "after");
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(111);
    }

    /// <summary>GIVEN a <c>When</c> whose predicate rejects the state WHEN executed THEN the branch is skipped.</summary>
    [Fact]
    public async Task When_ShouldSkipTheBranchWhenThePredicateRejects()
    {
        var executed = new List<string>();
        var workflow = WorkflowBuilder<int>.Create()
            .Then(s =>
            {
                executed.Add("before");
                return Result<int>.Success(s + 1);
            })
            .When(s => s == 99, branch => branch.Then(s =>
            {
                executed.Add("branch");
                return Result<int>.Success(s + 10);
            }))
            .Then(s =>
            {
                executed.Add("after");
                return Result<int>.Success(s + 100);
            })
            .Build();

        var result = await workflow.RunAsync(0);

        executed.Should().Equal("before", "after");
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(101);
    }

    /// <summary>GIVEN a <c>Branch</c> WHEN the predicate changes between runs THEN it selects the matching branch from the current state.</summary>
    [Fact]
    public async Task Branch_ShouldSelectTheMatchingBranchFromTheCurrentState()
    {
        var executed = new List<string>();
        var workflow = WorkflowBuilder<int>.Create()
            .Then(s => Result<int>.Success(s + 1))
            .Branch(
                s => s > 0,
                onTrue: branch => branch.Then(s =>
                {
                    executed.Add($"true:{s}");
                    return Result<int>.Success(s + 10);
                }),
                onFalse: branch => branch.Then(s =>
                {
                    executed.Add($"false:{s}");
                    return Result<int>.Success(s - 10);
                }))
            .Build();

        var trueResult = await workflow.RunAsync(0);
        executed.Should().Equal("true:1");
        trueResult.TryGetValue(out var trueValue).Should().BeTrue();
        trueValue.Should().Be(11);

        executed.Clear();
        var falseResult = await workflow.RunAsync(-5);
        executed.Should().Equal("false:-4");
        falseResult.TryGetValue(out var falseValue).Should().BeTrue();
        falseValue.Should().Be(-14);
    }

    /// <summary>GIVEN a branch containing nested conditions WHEN executed THEN nesting evaluates on the running state.</summary>
    [Fact]
    public async Task Branch_ShouldSupportNestedConditions()
    {
        var executed = new List<string>();
        var workflow = WorkflowBuilder<int>.Create()
            .Branch(
                s => s > 0,
                onTrue: branch => branch
                    .When(s => s > 10, inner => inner.Then(s =>
                    {
                        executed.Add($"gt10:{s}");
                        return Result<int>.Success(s + 1);
                    }))
                    .Branch(
                        s => s == 5,
                        onTrue: inner => inner.Then(s =>
                        {
                            executed.Add($"eq5:{s}");
                            return Result<int>.Success(s + 100);
                        }),
                        onFalse: inner => inner.Then(s =>
                        {
                            executed.Add($"not5:{s}");
                            return Result<int>.Success(s);
                        })),
                onFalse: branch => branch.Then(s =>
                {
                    executed.Add($"negative:{s}");
                    return Result<int>.Success(s - 1);
                }))
            .Build();

        var fiveResult = await workflow.RunAsync(5);
        executed.Should().Equal("eq5:5");
        fiveResult.TryGetValue(out var fiveValue).Should().BeTrue();
        fiveValue.Should().Be(105);

        executed.Clear();
        var twentyResult = await workflow.RunAsync(20);
        executed.Should().Equal("gt10:20", "not5:21");
        twentyResult.TryGetValue(out var twentyValue).Should().BeTrue();
        twentyValue.Should().Be(21);

        executed.Clear();
        var negativeResult = await workflow.RunAsync(-3);
        executed.Should().Equal("negative:-3");
        negativeResult.TryGetValue(out var negativeValue).Should().BeTrue();
        negativeValue.Should().Be(-4);
    }

    /// <summary>GIVEN a skipped branch with nested conditions WHEN executed THEN nested predicates and steps do not run.</summary>
    [Fact]
    public async Task SkippedBranch_ShouldNotEvaluateNestedPredicatesOrSteps()
    {
        var predicateCalls = 0;
        var stepCalls = 0;
        var workflow = WorkflowBuilder<int>.Create()
            .Branch(
                _ => false,
                onTrue: branch => branch.When(
                    _ =>
                    {
                        predicateCalls++;
                        return true;
                    },
                    inner => inner.Then(s =>
                    {
                        stepCalls++;
                        return Result<int>.Success(s);
                    })),
                onFalse: branch => branch.Then(s => Result<int>.Success(s + 1)))
            .Build();

        var result = await workflow.RunAsync(0);

        predicateCalls.Should().Be(0);
        stepCalls.Should().Be(0);
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(1);
    }

    /// <summary>GIVEN compensations inside an executed branch WHEN a later outer step fails THEN all compensations unwind in reverse order with the last state.</summary>
    [Fact]
    public async Task BranchCompensations_ShouldUnwindWithOuterStepsInReverseOrder()
    {
        var order = new List<string>();
        var workflow = WorkflowBuilder<string>.Create()
            .ThenCompensated(
                s => Result<string>.Success(s + ":outer1"),
                s =>
                {
                    order.Add($"outer1@{s}");
                    return Result.Success();
                })
            .When(_ => true, branch => branch
                .ThenCompensated(
                    s => Result<string>.Success(s + ":branch1"),
                    s =>
                    {
                        order.Add($"branch1@{s}");
                        return Result.Success();
                    })
                .ThenCompensated(
                    s => Result<string>.Success(s + ":branch2"),
                    s =>
                    {
                        order.Add($"branch2@{s}");
                        return Result.Success();
                    }))
            .ThenCompensated(
                s => Result<string>.Success(s + ":outer2"),
                s =>
                {
                    order.Add($"outer2@{s}");
                    return Result.Success();
                })
            .Then(_ => Result<string>.Failure(Error.Failure("FAIL")))
            .Build();

        var result = await workflow.RunAsync("s");

        const string LastState = "s:outer1:branch1:branch2:outer2";
        order.Should().Equal(
            $"outer2@{LastState}",
            $"branch2@{LastState}",
            $"branch1@{LastState}",
            $"outer1@{LastState}");
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("FAIL"));
    }

    /// <summary>GIVEN a failure inside a branch WHEN executed THEN later outer steps do not run and branch and outer compensations unwind.</summary>
    [Fact]
    public async Task BranchFailure_ShouldShortCircuitAndUnwindCompensations()
    {
        var order = new List<string>();
        var afterRan = false;
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(
                s => Result<int>.Success(s + 1),
                s =>
                {
                    order.Add($"outer@{s}");
                    return Result.Success();
                })
            .When(_ => true, branch => branch
                .ThenCompensated(
                    s => Result<int>.Success(s + 1),
                    s =>
                    {
                        order.Add($"branch@{s}");
                        return Result.Success();
                    })
                .Then(_ => Result<int>.Failure(Error.Failure("BRANCH_FAIL"))))
            .Then(s =>
            {
                afterRan = true;
                return Result<int>.Success(s);
            })
            .Build();

        var result = await workflow.RunAsync(0);

        order.Should().Equal("branch@2", "outer@2");
        afterRan.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error!.Error.Should().Be(Error.Failure("BRANCH_FAIL"));
    }

    /// <summary>GIVEN a branch predicate that throws WHEN executed THEN the exception propagates without compensations.</summary>
    [Fact]
    public async Task BranchPredicateException_ShouldPropagateWithoutCompensations()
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
            .When(_ => throw new InvalidOperationException("predicate boom"), _ => { })
            .Build();

        await FluentActions.Awaiting(async () => await workflow.RunAsync(0))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("predicate boom");
        compensated.Should().BeFalse();
    }
}
