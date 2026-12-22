// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Workflow.Tests;

/// <summary>Builder creation, fluent returns, argument validation and snapshot semantics.</summary>
public class WorkflowBuilderTests
{
    /// <summary>GIVEN <c>Create</c> WHEN called twice THEN each call returns a distinct builder.</summary>
    [Fact]
    public void Create_ShouldReturnANewBuilderEachTime()
    {
        var first = WorkflowBuilder<int>.Create();
        var second = WorkflowBuilder<int>.Create();

        first.Should().NotBeNull();
        second.Should().NotBeNull();
        first.Should().NotBeSameAs(second);
    }

    /// <summary>GIVEN a builder WHEN every fluent method is called THEN each returns the same instance.</summary>
    [Fact]
    public void BuilderMethods_ShouldReturnTheSameBuilder()
    {
        var builder = WorkflowBuilder<int>.Create();

        builder.Then(s => Result<int>.Success(s)).Should().BeSameAs(builder);
        builder.Then((s, _) => Task.FromResult(Result<int>.Success(s))).Should().BeSameAs(builder);
        builder.ThenCompensated(s => Result<int>.Success(s), _ => Result.Success()).Should().BeSameAs(builder);
        builder.ThenCompensated(
            (s, _) => Task.FromResult(Result<int>.Success(s)),
            (_, _) => Task.FromResult(Result.Success())).Should().BeSameAs(builder);
        builder.When(_ => true, branch => branch.Then(s => Result<int>.Success(s))).Should().BeSameAs(builder);
        builder.Branch(
            _ => true,
            onTrue: branch => branch.Then(s => Result<int>.Success(s)),
            onFalse: branch => branch.Then(s => Result<int>.Success(s))).Should().BeSameAs(builder);
        builder.Recover((s, _) => Result<int>.Success(s)).Should().BeSameAs(builder);
        builder.Recover((s, _, _) => Task.FromResult(Result<int>.Success(s))).Should().BeSameAs(builder);
    }

    /// <summary>GIVEN a branch builder WHEN every fluent method is called THEN each returns the same instance.</summary>
    [Fact]
    public void BranchBuilderMethods_ShouldReturnTheSameBranchBuilder()
    {
        WorkflowBranchBuilder<int>? captured = null;

        WorkflowBuilder<int>.Create().When(_ => true, branch =>
        {
            captured = branch;
            branch.Then(s => Result<int>.Success(s)).Should().BeSameAs(branch);
            branch.Then((s, _) => Task.FromResult(Result<int>.Success(s))).Should().BeSameAs(branch);
            branch.ThenCompensated(s => Result<int>.Success(s), _ => Result.Success()).Should().BeSameAs(branch);
            branch.ThenCompensated(
                (s, _) => Task.FromResult(Result<int>.Success(s)),
                (_, _) => Task.FromResult(Result.Success())).Should().BeSameAs(branch);
            branch.When(_ => true, inner => inner.Then(s => Result<int>.Success(s))).Should().BeSameAs(branch);
            branch.Branch(
                _ => true,
                onTrue: inner => inner.Then(s => Result<int>.Success(s)),
                onFalse: inner => inner.Then(s => Result<int>.Success(s))).Should().BeSameAs(branch);
        });

        captured.Should().NotBeNull();
    }

    /// <summary>GIVEN builder methods WHEN any argument is null THEN they throw <see cref="ArgumentNullException"/>.</summary>
    [Fact]
    public void BuilderMethods_ShouldRejectNullArguments()
    {
        var builder = WorkflowBuilder<int>.Create();

        Action thenSync = () => builder.Then((Func<int, Result<int>>)null!);
        Action thenAsync = () => builder.Then((Func<int, CancellationToken, Task<Result<int>>>)null!);
        Action compensatedSyncStep = () => builder.ThenCompensated(
            (Func<int, Result<int>>)null!, _ => Result.Success());
        Action compensatedSyncCompensation = () => builder.ThenCompensated(
            s => Result<int>.Success(s), (Func<int, Result>)null!);
        Action compensatedAsyncStep = () => builder.ThenCompensated(
            (Func<int, CancellationToken, Task<Result<int>>>)null!,
            (_, _) => Task.FromResult(Result.Success()));
        Action compensatedAsyncCompensation = () => builder.ThenCompensated(
            (s, _) => Task.FromResult(Result<int>.Success(s)),
            (Func<int, CancellationToken, Task<Result>>)null!);
        Action whenCondition = () => builder.When(null!, _ => { });
        Action whenBranch = () => builder.When(_ => true, (Action<WorkflowBranchBuilder<int>>)null!);
        Action branchCondition = () => builder.Branch(null!, _ => { }, _ => { });
        Action branchOnTrue = () => builder.Branch(_ => true, null!, _ => { });
        Action branchOnFalse = () => builder.Branch(_ => true, _ => { }, null!);
        Action recoverSync = () => builder.Recover((Func<int, Error, Result<int>>)null!);
        Action recoverAsync = () => builder.Recover(
            (Func<int, Error, CancellationToken, Task<Result<int>>>)null!);

        thenSync.Should().Throw<ArgumentNullException>();
        thenAsync.Should().Throw<ArgumentNullException>();
        compensatedSyncStep.Should().Throw<ArgumentNullException>();
        compensatedSyncCompensation.Should().Throw<ArgumentNullException>();
        compensatedAsyncStep.Should().Throw<ArgumentNullException>();
        compensatedAsyncCompensation.Should().Throw<ArgumentNullException>();
        whenCondition.Should().Throw<ArgumentNullException>();
        whenBranch.Should().Throw<ArgumentNullException>();
        branchCondition.Should().Throw<ArgumentNullException>();
        branchOnTrue.Should().Throw<ArgumentNullException>();
        branchOnFalse.Should().Throw<ArgumentNullException>();
        recoverSync.Should().Throw<ArgumentNullException>();
        recoverAsync.Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN branch builder methods WHEN any argument is null THEN they throw <see cref="ArgumentNullException"/>.</summary>
    [Fact]
    public void BranchBuilderMethods_ShouldRejectNullArguments()
    {
        WorkflowBranchBuilder<int>? captured = null;
        WorkflowBuilder<int>.Create().When(_ => true, branch => captured = branch);

        captured.Should().NotBeNull();
        var branchBuilder = captured!;

        Action thenSync = () => branchBuilder.Then((Func<int, Result<int>>)null!);
        Action thenAsync = () => branchBuilder.Then((Func<int, CancellationToken, Task<Result<int>>>)null!);
        Action compensatedSyncStep = () => branchBuilder.ThenCompensated(
            (Func<int, Result<int>>)null!, _ => Result.Success());
        Action compensatedSyncCompensation = () => branchBuilder.ThenCompensated(
            s => Result<int>.Success(s), (Func<int, Result>)null!);
        Action compensatedAsyncStep = () => branchBuilder.ThenCompensated(
            (Func<int, CancellationToken, Task<Result<int>>>)null!,
            (_, _) => Task.FromResult(Result.Success()));
        Action compensatedAsyncCompensation = () => branchBuilder.ThenCompensated(
            (s, _) => Task.FromResult(Result<int>.Success(s)),
            (Func<int, CancellationToken, Task<Result>>)null!);
        Action whenCondition = () => branchBuilder.When(null!, _ => { });
        Action whenBranch = () => branchBuilder.When(
            _ => true, (Action<WorkflowBranchBuilder<int>>)null!);
        Action branchCondition = () => branchBuilder.Branch(null!, _ => { }, _ => { });
        Action branchOnTrue = () => branchBuilder.Branch(_ => true, null!, _ => { });
        Action branchOnFalse = () => branchBuilder.Branch(_ => true, _ => { }, null!);

        thenSync.Should().Throw<ArgumentNullException>();
        thenAsync.Should().Throw<ArgumentNullException>();
        compensatedSyncStep.Should().Throw<ArgumentNullException>();
        compensatedSyncCompensation.Should().Throw<ArgumentNullException>();
        compensatedAsyncStep.Should().Throw<ArgumentNullException>();
        compensatedAsyncCompensation.Should().Throw<ArgumentNullException>();
        whenCondition.Should().Throw<ArgumentNullException>();
        whenBranch.Should().Throw<ArgumentNullException>();
        branchCondition.Should().Throw<ArgumentNullException>();
        branchOnTrue.Should().Throw<ArgumentNullException>();
        branchOnFalse.Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN a built workflow WHEN the builder adds steps later THEN the workflow keeps its snapshot.</summary>
    [Fact]
    public async Task Build_ShouldSnapshotNodesAgainstLaterBuilderChanges()
    {
        var builder = WorkflowBuilder<int>.Create()
            .Then(s => Result<int>.Success(s + 1));
        var workflow = builder.Build();

        builder.Then(s => Result<int>.Success(s + 100));

        var result = await workflow.RunAsync(0);

        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(1);
    }

    /// <summary>GIVEN a built workflow WHEN the recovery handler is replaced later THEN the workflow keeps the original.</summary>
    [Fact]
    public async Task Build_ShouldSnapshotTheRecoveryHandler()
    {
        var builder = WorkflowBuilder<int>.Create()
            .Then(_ => Result<int>.Failure(Error.Failure("E")))
            .Recover((_, _) => Result<int>.Success(1));
        var first = builder.Build();

        builder.Recover((_, _) => Result<int>.Success(2));
        var second = builder.Build();

        var firstResult = await first.RunAsync(0);
        var secondResult = await second.RunAsync(0);

        firstResult.TryGetValue(out var firstValue).Should().BeTrue();
        firstValue.Should().Be(1);
        secondResult.TryGetValue(out var secondValue).Should().BeTrue();
        secondValue.Should().Be(2);
    }

    /// <summary>GIVEN a branch builder captured from <c>When</c> WHEN mutated after configuration THEN the branch keeps its snapshot.</summary>
    [Fact]
    public async Task When_ShouldSnapshotTheBranchBuilder()
    {
        WorkflowBranchBuilder<int>? captured = null;
        var builder = WorkflowBuilder<int>.Create()
            .When(_ => true, branch =>
            {
                captured = branch;
                branch.Then(s => Result<int>.Success(s + 1));
            });

        captured.Should().NotBeNull();
        captured!.Then(s => Result<int>.Success(s + 100));

        var result = await builder.Build().RunAsync(0);

        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(1);
    }
}
