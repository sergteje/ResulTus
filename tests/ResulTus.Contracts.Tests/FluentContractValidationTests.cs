// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using ResulTus.Validation;

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises the fluent validator through its public entry points.</summary>
public sealed class FluentContractValidationTests
{
    /// <summary>Nested member paths and issue order survive a failed validation.</summary>
    [Fact]
    public void Validate_ReportsNestedPathsAndIssuesInDeclarationOrder()
    {
        IContractValidator<Model> validator = new InlineValidator(rules =>
        {
            rules.For(x => x.Request.Email).NotEmpty().Must(static value => value!.Contains('@'));
            rules.For(x => x.Name).NotNull();
        });

        var (success, _, errors) = validator.Validate(new(null, new("")));

        success.Should().BeFalse();
        errors!.Issues.Should().Equal(
            new ValidationIssue("Request.Email", "'Request.Email' must not be empty.", "Contract.NotEmpty"),
            new ValidationIssue("Request.Email", "'Request.Email' is invalid.", "Contract.Must"),
            new ValidationIssue("Name", "'Name' must not be null.", "Contract.NotNull"));
    }

    /// <summary>A synchronous rule set produces an already-completed async result.</summary>
    [Fact]
    public async Task ValidateAsync_WithOnlySyncRules_CompletesAndReturnsTheOriginalInstance()
    {
        var model = new Model("name", new("a@b"));
        IContractAsyncValidator<Model> validator = new InlineValidator(rules =>
            rules.For(x => x.Name).NotNull());

        var pending = validator.ValidateAsync(model, CancellationToken.None);

        pending.IsCompletedSuccessfully.Should().BeTrue();
        var (_, value, _) = await pending;
        value.Should().BeSameAs(model);
    }

    /// <summary>A computed field requires an explicit path at registration.</summary>
    [Fact]
    public void RuleFor_RejectsComputedGetterWithoutAnExplicitPath()
    {
        Action construct = () => _ = new InlineValidator(rules => rules.For(x => x.Name!.Trim()).NotNull());

        construct.Should().Throw<ArgumentException>().WithParameterName("getterExpression")
            .WithMessage("*x => x.Name!.Trim()*");
    }

    /// <summary>An explicitly named computed field may still be renamed.</summary>
    [Fact]
    public void RuleFor_AcceptsExplicitPathAndCanRenameTheWholeChain()
    {
        var validator = new InlineValidator(rules => rules.For(x => x.Name?.Trim(), propertyName: "Trimmed")
            .NotNull().OverridePropertyName("PublicName"));

        var (_, _, errors) = validator.Validate(new(null, new(null)));

        errors!.Issues.Should().Equal(new ValidationIssue(
            "PublicName", "'PublicName' must not be null.", "Contract.NotNull"));
    }

    /// <summary>Chain and class cascades stop at distinct boundaries.</summary>
    [Theory]
    [InlineData(CascadeMode.Continue, CascadeMode.Continue, 3)]
    [InlineData(CascadeMode.Stop, CascadeMode.Continue, 2)]
    [InlineData(CascadeMode.Continue, CascadeMode.Stop, 2)]
    public void Cascade_StopsOnlyAtTheConfiguredLevel(CascadeMode rules, CascadeMode @class, int expected)
    {
        var model = new Model("", new(null));
        var validator = new InlineValidator(configure =>
        {
            configure.For(x => x.Name).Must(static _ => false).Cascade(rules).Must(static _ => false);
            configure.For(x => x.Request.Email).NotNull();
        }, @class);

        var (_, _, errors) = validator.Validate(model);

        errors!.Issues.Should().HaveCount(expected);
        errors.Issues[0].Field.Should().Be("Name");
        errors.Issues[^1].Field.Should().Be(@class == CascadeMode.Stop ? "Name" : "Request.Email");
    }

    /// <summary>Skipping a rule leaves subsequent rules eligible to run.</summary>
    [Fact]
    public void WhenAndUnless_ApplyToTheirRuleAndDoNotCountAsFailuresWhenSkipped()
    {
        int checks = 0;
        var validator = new InlineValidator(rules => rules.For(x => x.Name)
            .Must(static _ => throw new InvalidOperationException()).When(_ => ++checks == 0)
            .Must(static _ => throw new InvalidOperationException()).Unless((_, value) => value == "name")
            .Must(static (model, value) => model.Request.Email == value)
            .Cascade(CascadeMode.Stop));

        var (_, _, errors) = validator.Validate(new("name", new("different")));

        checks.Should().Be(1);
        errors!.Issues.Should().Equal(new ValidationIssue("Name", "'Name' is invalid.", "Contract.Must"));
    }

    /// <summary>Validation awaits the async rule and retains its caller's cancellation token.</summary>
    [Fact]
    public async Task ValidateAsync_AwaitsRulesInOrderAndPassesCancellationThroughUnchanged()
    {
        using var source = new CancellationTokenSource();
        var entered = new TaskCompletionSource<CancellationToken>();
        var release = new TaskCompletionSource();
        var validator = new InlineValidator(rules => rules.For(x => x.Name)
            .Must(static _ => false)
            .MustAsync(async (model, value, token) =>
            {
                entered.SetResult(token);
                value.Should().BeSameAs(model.Name);
                await release.Task;
                token.ThrowIfCancellationRequested();
                return true;
            })
            .Must(static _ => throw new InvalidOperationException()));
        var instance = new Model("name", new(null));

        Action sync = () => validator.Validate(instance);
        sync.Should().Throw<InvalidOperationException>().WithMessage("*ValidateAsync*");
        var pending = validator.ValidateAsync(instance, source.Token).AsTask();

        entered.Task.IsCompletedSuccessfully.Should().BeTrue();
        (await entered.Task).Should().Be(source.Token);
        pending.IsCompleted.Should().BeFalse();
        source.Cancel();
        release.SetResult();
        Func<Task> validation = () => pending;
        (await validation.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken
            .Should().Be(source.Token);
    }

    /// <summary>Async rules report issues in their declaration positions.</summary>
    [Fact]
    public async Task ValidateAsync_ReportsSyncAndAsyncFailuresInDeclarationOrder()
    {
        var validator = new InlineValidator(rules => rules.For(x => x.Name)
            .Must(static _ => false)
            .MustAsync(static (_, _) => ValueTask.FromResult(false))
            .Must(static _ => false));

        var (_, _, errors) = await validator.ValidateAsync(new("name", new(null)), CancellationToken.None);

        errors!.Issues.Should().Equal(
            new ValidationIssue("Name", "'Name' is invalid.", "Contract.Must"),
            new ValidationIssue("Name", "'Name' is invalid.", "Contract.MustAsync"),
            new ValidationIssue("Name", "'Name' is invalid.", "Contract.Must"));
    }

    /// <summary>Arguments and predicates are not validation failures.</summary>
    [Fact]
    public void Validate_RejectsNullAndDoesNotConvertThrownPredicatesIntoIssues()
    {
        var thrown = new FormatException("predicate");
        var validator = new InlineValidator(rules => rules.For(x => x.Name).Must(_ => throw thrown));

        Action nil = () => validator.Validate(null!);
        Action invalid = () => validator.Validate(new("name", new(null)));

        nil.Should().Throw<ArgumentNullException>().WithParameterName("instance");
        invalid.Should().Throw<FormatException>().Which.Should().BeSameAs(thrown);
    }

    /// <summary>Concurrent calls do not share issues; active validators reject builder changes.</summary>
    [Fact]
    public async Task ValidateAsync_KeepsConcurrentCallsIsolatedAndFreezesBuilders()
    {
        var release = new TaskCompletionSource();
        ContractRuleBuilder<Model, string?>? builder = null;
        var validator = new InlineValidator(rules => builder = rules.For(x => x.Name)
            .MustAsync(async (value, _) =>
            {
                await release.Task;
                return value == "valid";
            }));

        var failed = validator.ValidateAsync(new("invalid", new(null)), CancellationToken.None);
        var passed = validator.ValidateAsync(new("valid", new(null)), CancellationToken.None);
        Action mutate = () => builder!.NotNull();
        mutate.Should().Throw<InvalidOperationException>();
        release.SetResult();

        var (_, _, errors) = await failed;
        errors!.Issues.Should().Equal(new ValidationIssue("Name", "'Name' is invalid.", "Contract.MustAsync"));
        (await passed).IsSuccess.Should().BeTrue();
    }

    /// <summary>Cancellation belongs to one validation, not to the shared validator.</summary>
    [Fact]
    public async Task ValidateAsync_CancellingOneCallDoesNotCancelAnother()
    {
        using var firstSource = new CancellationTokenSource();
        using var secondSource = new CancellationTokenSource();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var validator = new InlineValidator(rules => rules.For(x => x.Name)
            .MustAsync(async (_, token) =>
            {
                await release.Task.WaitAsync(token);
                return true;
            }));
        var model = new Model("name", new(null));
        var first = validator.ValidateAsync(model, firstSource.Token).AsTask();
        var second = validator.ValidateAsync(model, secondSource.Token).AsTask();

        firstSource.Cancel();
        Func<Task> cancelled = () => first;
        (await cancelled.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken
            .Should().Be(firstSource.Token);
        second.IsCompleted.Should().BeFalse();
        release.SetResult();

        var (_, value, error) = await second;
        value.Should().BeSameAs(model);
        error.Should().BeNull();
    }

    /// <summary>An already cancelled call never runs the first rule.</summary>
    [Fact]
    public async Task ValidateAsync_WithPreCancelledTokenSkipsRules()
    {
        var validator = new InlineValidator(rules => rules.For(x => x.Name)
            .Must(static _ => throw new InvalidOperationException("The rule must not run.")));
        using var source = new CancellationTokenSource();
        source.Cancel();

        Func<Task> validate = () => validator.ValidateAsync(new("name", new(null)), source.Token).AsTask();

        (await validate.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken
            .Should().Be(source.Token);
    }

    private sealed record Model(string? Name, Request Request);
    private sealed record Request(string? Email);

    private sealed class InlineValidator : ContractValidator<Model>
    {
        internal InlineValidator(Action<InlineValidator> configure, CascadeMode classCascade = CascadeMode.Continue)
        {
            ClassLevelCascadeMode = classCascade;
            configure(this);
        }

        internal ContractRuleBuilder<Model, TProperty> For<TProperty>(
            Func<Model, TProperty> getter,
            string? propertyName = null,
            [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(getter))] string? getterExpression = null)
            => RuleFor(getter, propertyName, getterExpression);
    }
}
