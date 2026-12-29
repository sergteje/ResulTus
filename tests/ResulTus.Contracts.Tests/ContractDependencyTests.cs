// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Validation;

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises explicit prerequisites and isolated rule outcomes in fluent validation.</summary>
public sealed class ContractDependencyTests
{
    /// <summary>A diamond executes each prerequisite once in its existing rule order.</summary>
    [Fact]
    public void GivenDiamond_WhenValidating_ThenEachRuleRunsOnceInOrder()
    {
        List<string> calls = [];
        var validator = new ContractChildRuleBuilder<Model>();
        bool Record(string id)
        {
            calls.Add(id);
            return true;
        }

        validator.RuleFor(x => x.Start).Must(_ => Record("a")).WithRuleId("a");
        validator.RuleFor(x => x.End).Must(_ => Record("b")).WithRuleId("b").DependsOn("a");
        validator.RuleFor(x => x.Other).Must(_ => Record("c")).WithRuleId("c").DependsOn("a", "a");
        validator.RuleFor(x => x.Other).Must(_ => Record("d")).DependsOn("b").DependsOn("c", "b");

        validator.Validate(new Model(1, 2, 3)).IsSuccess.Should().BeTrue();
        calls.Should().Equal("a", "b", "c", "d");
    }

    /// <summary>Invalid graph configuration is rejected before any configured callback.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void GivenInvalidGraph_WhenValidating_ThenNoRuleRuns(int kind)
    {
        int calls = 0;
        var validator = new ContractChildRuleBuilder<Model>();
        bool Rule(int _)
        {
            calls++;
            return true;
        }

        var first = validator.RuleFor(x => x.Start).Must(Rule);
        var second = validator.RuleFor(x => x.End).Must(Rule).WithRuleId("b");
        switch (kind)
        {
            case 0:
                first.WithRuleId("b"); // Duplicate.
                break;
            case 1:
                second.DependsOn("missing");
                break;
            case 2:
                first.WithRuleId("a").DependsOn("b"); // Forward.
                break;
            case 3:
                second.DependsOn("b"); // Self.
                break;
            default:
                first.WithRuleId("a").DependsOn("b");
                second.DependsOn("a"); // Cycle.
                break;
        }

        Action run = () => validator.Validate(new Model(1, 2, 3));
        run.Should().Throw<InvalidOperationException>();
        calls.Should().Be(0);
    }

    /// <summary>Failed prerequisites suppress descendants without duplicating their own error.</summary>
    [Fact]
    public void GivenFailedPrerequisite_WhenValidating_ThenDependentCallbacksAreNotInvoked()
    {
        List<string> calls = [];
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.Start).Must(_ => false).WithErrorCode("START").WithRuleId("start");
        validator.When(_ =>
        {
            calls.Add("condition");
            return true;
        }, () => validator.RuleFor(x =>
        {
            calls.Add("getter");
            return x.End;
        }, propertyName: nameof(Model.End)).Must(_ =>
        {
            calls.Add("dependent");
            return false;
        }).WithRuleId("end").DependsOn("start"));
        validator.RuleFor(x => x.Other).Must(_ =>
        {
            calls.Add("transitive");
            return false;
        }).DependsOn("end");
        validator.RuleFor(x => x.Other).Must(_ =>
        {
            calls.Add("independent");
            return true;
        });

        var result = validator.Validate(new Model(0, 0, 1));
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Should().Be(
            new ValidationIssue("Start", "'Start' is invalid.", "START"));
        calls.Should().Equal("independent");
    }

    /// <summary>A skipped prerequisite is unavailable rather than an implicit success.</summary>
    [Fact]
    public void GivenSkippedPrerequisite_WhenDependentSelected_ThenTypedUnavailableIssueIsReturned()
    {
        int calls = 0;
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.Start).Must(_ => true).When(_ => false).WithRuleId("start");
        validator.RuleFor(x => x.End).Must(_ =>
        {
            calls++;
            return true;
        }).DependsOn("start");

        var result = validator.Validate(new Model(1, 2, 3));
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Should().Be(
            new ValidationIssue("End", "A prerequisite rule was not evaluated.", "Contract.DependencyUnavailable"));
        calls.Should().Be(0);
    }

    /// <summary>Property selection does not implicitly include excluded prerequisite paths.</summary>
    [Fact]
    public void GivenExplicitPathSelection_WhenPrerequisiteExcluded_ThenNoPrerequisiteOrDependentRuns()
    {
        List<string> calls = [];
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.Start).Must(_ =>
        {
            calls.Add("start");
            return true;
        }).WithRuleId("start");
        validator.RuleFor(x => x.End).Must((model, value) =>
        {
            calls.Add("end");
            return value >= model.Start;
        }).DependsOn("start");
        var model = new Model(1, 2, 3);

        var excluded = validator.ValidateSelected(model, ["End"]);
        excluded.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Code.Should().Be("Contract.DependencyUnavailable");
        calls.Should().BeEmpty();
        validator.ValidateSelected(model, ["End", "Start"]).IsSuccess.Should().BeTrue();
        calls.Should().Equal("start", "end");
    }

    /// <summary>Rule-set selection does not auto-enable a prerequisite in the default rule set.</summary>
    [Fact]
    public void GivenNamedRuleSet_WhenDefaultPrerequisiteExcluded_ThenUnavailableIsReported()
    {
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.Start).Must(_ => true).WithRuleId("start");
        validator.RuleSet("Import", () => validator.RuleFor(x => x.End).Must(_ => false).DependsOn("start"));
        var model = new Model(1, 2, 3);

        validator.Validate(model).IsSuccess.Should().BeTrue();
        var result = validator.Validate(model, "Import");
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Code.Should().Be("Contract.DependencyUnavailable");
    }

    /// <summary>Existing cascade stops the chain before any subsequent dependency callback.</summary>
    [Fact]
    public void GivenCascadeStop_WhenPrerequisiteFails_ThenFollowingRulesAreNotEvaluated()
    {
        int calls = 0;
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.Start).Cascade(CascadeMode.Stop)
            .Must(_ => false).WithRuleId("first")
            .Must(_ =>
            {
                calls++;
                return false;
            }).DependsOn("first");
        var result = validator.Validate(new Model(0, 0, 0));
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle();
        calls.Should().Be(0);
    }

    /// <summary>Child identity namespaces and collection element ledgers remain independent.</summary>
    [Fact]
    public void GivenChildRules_WhenCollectionContainsMixedResults_ThenEachElementHasIndependentOutcomes()
    {
        var validator = new ContractChildRuleBuilder<Container>();
        validator.RuleFor(x => x.Elements).NotNull().WithRuleId("required");
        validator.RuleForEach(x => x.Elements).NotEmpty().WithRuleId("collection").DependsOn("required")
            .ChildRules(child =>
            {
                child.RuleFor(x => x.Start).Must(value => value > 0).WithRuleId("required").WithErrorCode("START");
                child.RuleFor(x => x.End).Must((model, value) => value > model.Start)
                    .DependsOn("required").WithErrorCode("END");
            }).DependsOn("collection");

        var result = validator.Validate(new Container([new Model(0, 0, 0), new Model(1, 0, 0)]));
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Select(issue => (issue.Field, issue.Code)).Should().Equal(
            ("Elements[0].Start", "START"), ("Elements[1].End", "END"));
    }

    /// <summary>Children cannot reference IDs from a different validator namespace.</summary>
    [Fact]
    public void GivenChildDependencyOutsideNamespace_WhenConfigured_ThenItIsRejected()
    {
        var validator = new ContractChildRuleBuilder<Container>();
        validator.RuleFor(x => x.Elements).NotEmpty().WithRuleId("parent");
        Action configure = () => validator.RuleForEach(x => x.Elements).ChildRules(child =>
            child.RuleFor(x => x.Start).Must(_ => true).DependsOn("parent"));
        configure.Should().Throw<InvalidOperationException>();
    }

    /// <summary>Concurrent invocations keep async prerequisite outcomes and contexts isolated.</summary>
    [Fact]
    public async Task GivenConcurrentExecutions_WhenAsyncPrerequisiteCompletes_ThenOnlySuccessfulExecutionContinues()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int count = 0;
        int downstream = 0;
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.Start).MustAsyncWithContext<int>(async (_, value, context, _) =>
        {
            if (Interlocked.Increment(ref count) == 2)
                entered.TrySetResult();
            await release.Task;
            return value == context.Data;
        }).WithRuleId("start");
        validator.RuleFor(x => x.End).Must(_ =>
        {
            Interlocked.Increment(ref downstream);
            return true;
        }).DependsOn("start");
        var token = TestContext.Current.CancellationToken;
        var model = new Model(1, 2, 3);
        var first = validator.ValidateAsyncWithContext(model, new ContractValidationContext<int>(1), token).AsTask();
        var second = validator.ValidateAsyncWithContext(model, new ContractValidationContext<int>(2), token).AsTask();
        try { entered.Task.IsCompletedSuccessfully.Should().BeTrue(); }
        finally { release.TrySetResult(); }
        (await first).IsSuccess.Should().BeTrue();
        var failure = await second;
        failure.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Field.Should().Be("Start");
        downstream.Should().Be(1);
    }

    /// <summary>Cancellation after an ignoring prerequisite callback takes precedence over rule failure.</summary>
    [Fact]
    public async Task GivenAsyncPrerequisiteWhenTokenCancelled_ThenOriginalCancellationPropagates()
    {
        using var source = new CancellationTokenSource();
        int calls = 0;
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.Start).MustAsync(async (_, _) =>
        {
            await Task.Yield();
            source.Cancel();
            return false;
        }).WithRuleId("start");
        validator.RuleFor(x => x.End).Must(_ =>
        {
            calls++;
            return true;
        }).DependsOn("start");
        Func<Task> run = () => validator.ValidateAsync(new Model(1, 2, 3), source.Token).AsTask();
        (await run.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        calls.Should().Be(0);
    }

    /// <summary>Predicate exceptions remain exceptions and never produce a synthetic dependency outcome.</summary>
    [Fact]
    public void GivenThrowingPrerequisite_WhenValidating_ThenOriginalExceptionPropagates()
    {
        var expected = new InvalidOperationException("test predicate failure");
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.Start).Must(_ => throw expected).WithRuleId("start");
        validator.RuleFor(x => x.End).Must(_ => true).DependsOn("start");
        Action run = () => validator.Validate(new Model(1, 2, 3));
        run.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(expected);
    }

    private sealed record Model(int Start, int End, int Other);
    private sealed record Container(Model[] Elements);
}
