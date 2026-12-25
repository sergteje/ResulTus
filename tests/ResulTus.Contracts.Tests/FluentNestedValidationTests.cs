// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using ResulTus.Validation;

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises nested validators, child rules, collections and custom rules.</summary>
public sealed class FluentNestedValidationTests
{
    /// <summary>Nested validator issues are appended at their parent rule position with the parent prefix.</summary>
    [Fact]
    public void SetValidator_PrefixesChildIssuesAtTheParentRulePosition()
    {
        var child = new Inline<Child>(r => r.For(x => x.Name).NotEmpty().Must(static _ => false));
        var validator = new Inline<Parent>(r =>
        {
            r.For(x => x.Name).NotEmpty();
            r.For(x => x.Child).SetValidator(child).Cascade(CascadeMode.Stop);
            r.For(x => x.Code).NotEmpty();
        });

        var (_, _, errors) = validator.Validate(new("", new(null, 0), ""));

        errors!.Issues.Should().Equal(
            new ValidationIssue("Name", "'Name' must not be empty.", "Contract.NotEmpty"),
            new ValidationIssue("Child.Name", "'Name' must not be empty.", "Contract.NotEmpty"),
            new ValidationIssue("Code", "'Code' must not be empty.", "Contract.NotEmpty"));
        validator.Validate(new("ok", null, "ok")).IsSuccess.Should().BeTrue();
    }

    /// <summary>A child validator with an empty field targets the parent property path.</summary>
    [Fact]
    public void SetValidator_MapsAnEmptyChildFieldToTheParentPath()
    {
        var parent = new Inline<Parent>(r => r.For(x => x.Child).SetValidator(new EmptyFieldValidator()));

        var (_, _, errors) = parent.Validate(new("ok", new("c", 1), "ok"));

        errors!.Issues.Should().Equal(new ValidationIssue("Child", "child failed", "Child.Code"));
    }

    /// <summary>Child rules configure a nested object and preserve null skipping.</summary>
    [Fact]
    public void ChildRules_ValidatesNestedPropertiesAndSkipsNull()
    {
        var validator = new Inline<Parent>(r => r.For(x => x.Child!).ChildRules(child =>
            child.RuleFor(x => x.Name).NotEmpty()));

        var (_, _, errors) = validator.Validate(new("ok", new("", 0), "ok"));

        errors!.Issues.Should().Equal(new ValidationIssue("Child.Name", "'Name' must not be empty.", "Contract.NotEmpty"));
        validator.Validate(new("ok", null, "ok")).IsSuccess.Should().BeTrue();
    }

    /// <summary>RuleForEach combines collection rules and indexed element child rules in declaration order.</summary>
    [Fact]
    public void RuleForEach_MixesCollectionRulesAndIndexedElementRules()
    {
        var validator = new Inline<CollectionModel>(r =>
            r.ForEach(x => x.Items)
                .NotEmpty()
                .MaximumLength(2)
                .ChildRules(item => item.RuleFor(x => x!.Id).NotEmpty()));

        var (_, _, errors) = validator.Validate(new([
            new Item("ok"), new Item(""), null,
        ]));

        errors!.Issues.Should().Equal(
            new ValidationIssue("Items", "'Items' must have a maximum length of 2. Actual: 3.", "Contract.MaximumLength"),
            new ValidationIssue("Items[1].Id", "'Id' must not be empty.", "Contract.NotEmpty"));
        var (_, _, nullErrors) = validator.Validate(new(null));
        nullErrors!.Issues.Should().Equal(new ValidationIssue("Items", "'Items' must not be empty.", "Contract.NotEmpty"));
        validator.Validate(new([new Item("ok"), null])).IsSuccess.Should().BeTrue();
    }

    /// <summary>A null collection violates a declared NotEmpty rule but skips element rules.</summary>
    [Fact]
    public void RuleForEach_NullCollectionReportsCollectionRuleOnly()
    {
        var validator = new Inline<CollectionModel>(r =>
            r.ForEach(x => x.Items).NotNull().ChildRules(item => item.RuleFor(x => x!.Id).NotEmpty()));

        var (_, _, errors) = validator.Validate(new(null));

        errors!.Issues.Should().Equal(new ValidationIssue("Items", "'Items' must not be null.", "Contract.NotNull"));
    }

    /// <summary>Collection Must predicates can inspect every element explicitly.</summary>
    [Fact]
    public void RuleForEach_CollectionMustInspectsTheCollection()
    {
        var validator = new Inline<CollectionModel>(r => r.ForEach(x => x.Items)
            .Must(static items => items is not null && AllHaveId(items)));

        var (_, _, errors) = validator.Validate(new([new Item("ok"), new Item("")]));

        errors!.Issues.Should().Equal(new ValidationIssue("Items", "'Items' is invalid.", "Contract.Must"));
        validator.Validate(new(null)).IsSuccess.Should().BeTrue();
    }

    /// <summary>Validator-level conditions apply to every chain declared in their action and compose with And.</summary>
    [Fact]
    public void ValidatorWhen_ComposesConditionsForDeclaredRules()
    {
        int outerChecks = 0;
        var validator = new Inline<GateModel>(r =>
        {
            r.For(x => x.Name).NotEmpty();
            r.When(x =>
            {
                outerChecks++;
                return x.Active;
            }, () =>
            {
                r.For(x => x.Email).NotEmpty();
                r.When(x => x.Flag, () => r.For(x => x.Code).NotEmpty());
            });
        });

        validator.Validate(new("ok", null, false, false, "")).IsSuccess.Should().BeTrue();
        outerChecks.Should().Be(1);
        var (_, _, errors) = validator.Validate(new("", null, true, false, ""));
        errors!.Issues.Should().Equal(
            new ValidationIssue("Name", "'Name' must not be empty.", "Contract.NotEmpty"),
            new ValidationIssue("Email", "'Email' must not be empty.", "Contract.NotEmpty"));
        Issues(validator.Validate(new("ok", "e", true, true, ""))).Should().ContainSingle(
            issue => issue.Field == "Code");
    }

    /// <summary>Validator-level Unless inverts its condition.</summary>
    [Fact]
    public void ValidatorUnless_AppliesInverseCondition()
    {
        var validator = new Inline<GateModel>(r =>
            r.Unless(x => x.Active, () => r.For(x => x.Name).NotEmpty()));

        validator.Validate(new("", "e", true, false, "")).IsSuccess.Should().BeTrue();
        Issues(validator.Validate(new("", "e", false, false, ""))).Should().ContainSingle(
            issue => issue.Field == "Name");
    }

    /// <summary>Custom rules can add multiple failures with explicit fields and codes in order.</summary>
    [Fact]
    public void Custom_ReportsConfiguredFailuresAndParticipatesInCascade()
    {
        var validator = new Inline<GateModel>(r => r.For(x => x.Name)
            .Custom((value, context) =>
            {
                context.AddFailure("first " + context.PropertyName);
                context.AddFailure("second", "Second.Code", "Other");
                context.AddFailure("third", errorCode: "Third.Code");
            })
            .WithErrorCode("Custom.Default")
            .Cascade(CascadeMode.Stop)
            .Must(static _ => false)
            .Custom((_, context) => context.AddFailure("not reached")));

        var (_, _, errors) = validator.Validate(new("value", "e", false, false, ""));

        errors!.Issues.Should().Equal(
            new ValidationIssue("Name", "first Name", "Custom.Default"),
            new ValidationIssue("Other", "second", "Second.Code"),
            new ValidationIssue("Name", "third", "Third.Code"));
    }

    /// <summary>Custom async rules await and forward the caller's cancellation token.</summary>
    [Fact]
    public async Task CustomAsync_AwaitsAndForwardsCancellation()
    {
        using var source = new CancellationTokenSource();
        CancellationToken observed = default;
        var validator = new Inline<GateModel>(r => r.For(x => x.Name)
            .CustomAsync(async (value, context, token) =>
            {
                observed = token;
                await Task.Yield();
                token.ThrowIfCancellationRequested();
                if (value == "") context.AddFailure("empty async");
            }));

        var (_, _, errors) = await validator.ValidateAsync(new("", "e", false, false, ""), source.Token);

        observed.Should().Be(source.Token);
        errors!.Issues.Should().Equal(new ValidationIssue("Name", "empty async", "Contract.CustomAsync"));
        source.Cancel();
        Func<Task> run = () => validator.ValidateAsync(new("", "e", false, false, ""), source.Token).AsTask();
        (await run.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
    }

    /// <summary>Async nested validators are rejected by Validate and awaited by ValidateAsync in order.</summary>
    [Fact]
    public async Task SetValidator_AsyncChildPreservesOrderAndCancellation()
    {
        using var source = new CancellationTokenSource();
        CancellationToken observed = default;
        var child = new AsyncChildValidator(token => observed = token);
        var parent = new Inline<Parent>(r =>
        {
            r.For(x => x.Name).NotEmpty();
            r.For(x => x.Child).SetValidator(child);
            r.For(x => x.Code).NotEmpty();
        });
        var model = new Parent("", new("", 0), "");

        Action sync = () => parent.Validate(model);
        sync.Should().Throw<InvalidOperationException>().WithMessage("*ValidateAsync*");
        var (_, _, errors) = await parent.ValidateAsync(model, source.Token);

        observed.Should().Be(source.Token);
        errors!.Issues.Select(issue => issue.Field).Should().Equal("Name", "Child.Name", "Code");
    }

    /// <summary>Factories resolve child validators at validation and reject null results.</summary>
    [Fact]
    public void SetValidator_FactoriesResolveLazilyAndRejectNull()
    {
        var child = new Inline<Child>(r => r.For(x => x.Name).NotEmpty());
        int resolutions = 0;
        var parent = new Inline<Parent>(r => r.For(x => x.Child).SetValidator(() =>
        {
            resolutions++;
            return child;
        }));
        var nullParent = new Inline<Parent>(r => r.For(x => x.Child).SetValidator(() =>
            (IContractValidator<Child>)null!));

        parent.Validate(new("ok", new("", 0), "ok")).IsSuccess.Should().BeFalse();
        parent.Validate(new("ok", new("", 0), "ok")).IsSuccess.Should().BeFalse();
        resolutions.Should().Be(2);
        Action run = () => nullParent.Validate(new("ok", new("c", 0), "ok"));
        run.Should().Throw<InvalidOperationException>().WithMessage("*returned null*");
    }

    /// <summary>Fluent validators compose generated attribute validators with the same field prefix convention.</summary>
    [Fact]
    public void SetValidator_ComposesAGeneratedValidator()
    {
        const string source = """
            using ResulTus;
            using ResulTus.Contracts;

            namespace Sample;

            [Contract]
            public sealed class Address
            {
                [ContractRequired]
                public string? City { get; set; }
            }

            public sealed class Order
            {
                public Address? Address { get; set; }
            }

            public sealed class OrderValidator : ContractValidator<Order>
            {
                public OrderValidator() => RuleFor(x => x.Address).SetValidator(AddressValidator.Instance);
            }

            public static class Probe
            {
                public static string Invalid()
                    => __ContractProbe.Describe(new OrderValidator().Validate(
                        new Order { Address = new Address { City = null } }));

                public static string Valid()
                    => __ContractProbe.Describe(new OrderValidator().Validate(
                        new Order { Address = new Address { City = "City" } }));

                public static string Empty()
                    => __ContractProbe.Describe(new OrderValidator().Validate(new Order { Address = null }));
            }
            """;

        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Invalid").Should()
            .Be("Address.City:A value is required.:Contract.Required");
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Valid").Should().Be("ok");
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Empty").Should().Be("ok");
    }

    private sealed record Child(string? Name, int Age);
    private sealed record Parent(string? Name, Child? Child, string? Code);
    private sealed record Item(string? Id);
    private sealed record CollectionModel(IEnumerable<Item?>? Items);
    private sealed record GateModel(string? Name, string? Email, bool Active, bool Flag, string? Code);

    private static bool AllHaveId(IEnumerable<Item?> items)
    {
        foreach (var item in items)
        {
            if (item is null || string.IsNullOrEmpty(item.Id))
            {
                return false;
            }
        }

        return true;
    }

    private sealed class EmptyFieldValidator : IContractValidator<Child>
    {
        public Result<Child, ValidationErrors> Validate(Child instance)
            => Result<Child, ValidationErrors>.Failure(new ValidationErrors(
                [new ValidationIssue(string.Empty, "child failed", "Child.Code")]));
    }

    private sealed class AsyncChildValidator : IContractAsyncValidator<Child>
    {
        private readonly Action<CancellationToken> _observe;

        internal AsyncChildValidator(Action<CancellationToken> observe) => _observe = observe;

        public async ValueTask<Result<Child, ValidationErrors>> ValidateAsync(Child instance, CancellationToken cancellationToken)
        {
            _observe(cancellationToken);
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            return instance.Name == ""
                ? Result<Child, ValidationErrors>.Failure(new ValidationErrors(
                    [new ValidationIssue("Name", "'Child.Name' must not be empty.", "Contract.NotEmpty")]))
                : Result<Child, ValidationErrors>.Success(instance);
        }
    }

    private sealed class Inline<T> : ContractValidator<T>
    {
        internal Inline(Action<Inline<T>> configure) => configure(this);

        internal ContractRuleBuilder<T, TProperty> For<TProperty>(
            Func<T, TProperty> getter, [CallerArgumentExpression(nameof(getter))] string? expression = null)
            => RuleFor(getter, getterExpression: expression);

        internal ContractCollectionRuleBuilder<T, TElement> ForEach<TElement>(
            Func<T, IEnumerable<TElement>?> getter, [CallerArgumentExpression(nameof(getter))] string? expression = null)
            => RuleForEach(getter, getterExpression: expression);

        internal new void When(Func<T, bool> condition, Action rules) => base.When(condition, rules);
        internal new void Unless(Func<T, bool> condition, Action rules) => base.Unless(condition, rules);
    }

    private static IReadOnlyList<ValidationIssue> Issues(Result<GateModel, ValidationErrors> result)
        => result.TryGetError(out var errors) && errors is not null ? errors.Issues : [];

    private sealed class IncompleteValidator(bool empty) : IContractValidator<Child>
    {
        public Result<Child, ValidationErrors> Validate(Child instance)
            => empty ? Result<Child, ValidationErrors>.Failure(new ValidationErrors([])) : default;
    }

    /// <summary>Neither null nor empty failures can become a successful parent.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IncompleteChild_ShouldThrow(bool empty)
    {
        var parent = new Inline<Parent>(r => r.For(x => x.Child).SetValidator(new IncompleteValidator(empty)));
        Assert.Throws<InvalidOperationException>(() => parent.Validate(new Parent(null, new Child(null, 1), null)));
    }
}
