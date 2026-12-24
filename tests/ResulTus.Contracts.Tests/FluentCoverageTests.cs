// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using ResulTus.Validation;

namespace ResulTus.Contracts.Tests;

/// <summary>Additional public-interface probes covering builder forwarding and edge branches.</summary>
public sealed class FluentCoverageTests
{
    /// <summary>All RuleForEach collection methods forward and async element rules run sequentially.</summary>
    [Fact]
    public async Task CollectionBuilder_ForwardsCollectionRulesAndAsyncElements()
    {
        var validator = new Inline<CollectionModel>(r => r.ForEach(x => x.Items)
            .Length(1, 3)
            .MinimumLength(1)
            .Must(static items => items is not null)
            .Must(static (_, items) => items is not null)
            .MustAsync(static (items, token) => new ValueTask<bool>(items is not null && !token.IsCancellationRequested))
            .When(static _ => true)
            .When(static (_, items) => items is not null)
            .Unless(static _ => false)
            .Cascade(CascadeMode.Continue)
            .OverridePropertyName("Items")
            .WithMessage("ok")
            .WithErrorCode("Items.Ok")
            .ChildRules(item => item.RuleFor(x => x!.Id).NotEmpty().MustAsync(
                static async (value, _) =>
                {
                    await Task.Yield();
                    return value == "ok";
                })));
        var model = new CollectionModel([new Item("bad")]);

        Action sync = () => validator.Validate(model);
        sync.Should().Throw<InvalidOperationException>().WithMessage("*ValidateAsync*");
        var (_, _, errors) = await validator.ValidateAsync(model, CancellationToken.None);

        errors!.Issues.Should().Equal(
            new ValidationIssue("Items[0].Id", "'Id' is invalid.", "Contract.MustAsync"));
        (await validator.ValidateAsync(new CollectionModel([new Item("ok")]), CancellationToken.None))
            .IsSuccess.Should().BeTrue();
        (await validator.ValidateAsync(new CollectionModel(null), CancellationToken.None))
            .IsSuccess.Should().BeTrue();
    }

    /// <summary>Length and NotEmpty inspect a pure iterator sequence without materializing it.</summary>
    [Fact]
    public void LengthAndNotEmpty_HandlePureEnumerableSequences()
    {
        var validator = new Inline<SequenceModel>(r =>
        {
            r.For(x => x.Stream).NotEmpty().Length(1, 2);
            r.For(x => x.Number).Length(1, 2);
        });

        validator.Validate(new SequenceModel(Yield(1), 5)).IsSuccess.Should().BeTrue();
        var (_, _, errors) = validator.Validate(new SequenceModel(Yield(3), 5));
        errors!.Issues.Should().ContainSingle(issue => issue.Code == "Contract.Length");
    }

    /// <summary>Child rule builders forward validator-level conditions and rule sets.</summary>
    [Fact]
    public void ChildRules_ForwardValidatorConditionsAndRuleSets()
    {
        var validator = new Inline<ChildHost>(r => r.For(x => x.Child!).ChildRules(child =>
        {
            child.RuleSet("ChildSet", () => child.RuleFor(x => x.Name).NotEmpty());
            child.When(x => x.Age > 0, () => child.RuleFor(x => x.Name).NotEmpty());
            child.Unless(x => x.Age > 100, () => child.RuleFor(x => x.Name).NotEmpty());
        }));

        var (_, _, errors) = validator.Validate(new ChildHost(new Child(null, 1)));
        errors!.Issues.Should().HaveCount(2);
        validator.Validate(new ChildHost(new Child("ok", 1))).IsSuccess.Should().BeTrue();
    }

    /// <summary>Factory and fluent-child overloads cover lazy resolution, async children and type guards.</summary>
    [Fact]
    public async Task SetValidator_OverloadsResolveFactoriesAndRejectInvalidChildTypes()
    {
        var syncChild = new Inline<Child>(r => r.For(x => x.Name).NotEmpty());
        var asyncChild = new AsyncChildValidator(_ => { });
        var asyncFluentChild = new InlineAsyncChild();
        IContractValidator<Child> syncInterface = syncChild;
        IContractAsyncValidator<Child> asyncInterface = asyncChild;

        var interfaceParent = new Inline<Parent>(r => r.For(x => x.Child).SetValidator(() => syncInterface));
        interfaceParent.Validate(new Parent("ok", new("", 0), "ok")).IsSuccess.Should().BeFalse();

        var asyncFactoryParent = new Inline<Parent>(r =>
            r.For(x => x.Child).SetValidator(() => asyncInterface));
        var model = new Parent("ok", new("", 0), "ok");
        Action sync = () => asyncFactoryParent.Validate(model);
        sync.Should().Throw<InvalidOperationException>();
        (await asyncFactoryParent.ValidateAsync(model, CancellationToken.None)).IsSuccess.Should().BeFalse();

        var fluentAsyncParent = new Inline<Parent>(r =>
            r.For(x => x.Child).SetValidator(() => asyncFluentChild));
        Action fluentSync = () => fluentAsyncParent.Validate(model);
        fluentSync.Should().Throw<InvalidOperationException>().WithMessage("*ValidateAsync*");
        (await fluentAsyncParent.ValidateAsync(model, CancellationToken.None)).IsSuccess.Should().BeFalse();
        fluentAsyncParent.Validate(new Parent("ok", null, "ok")).IsSuccess.Should().BeTrue();

        Action wrongType = () => _ = new Inline<Parent>(r => r.For(x => x.Name).SetValidator(syncChild));
        wrongType.Should().Throw<InvalidOperationException>().WithMessage("*cannot validate property type*");
    }

    /// <summary>Templates handle escaped braces, null arguments, absent tokens and unterminated braces.</summary>
    [Fact]
    public void MessageTemplates_HandleEdgeBracesAndArguments()
    {
        var validator = new Inline<Box<int>>(r => r.For(x => x.Value).Equal(9)
            .WithMessage("{{escaped}} {0} {MinLength} {unknown} {", (object?)null));

        var (_, _, errors) = validator.Validate(new Box<int>(1));

        errors!.Issues.Should().Equal(new ValidationIssue(
            "Value", "{escaped}  {MinLength} {unknown} {", "Contract.Equal"));
    }

    /// <summary>Dynamic pattern model overload and provider localization work on the failure path.</summary>
    [Fact]
    public void DynamicPatterns_SupportModelOverloadProviderLocalizationAndNullSkip()
    {
        var validator = new LocalizedPatternValidator();

        validator.Validate(new PatternModel(null, "prefix")).IsSuccess.Should().BeTrue();
        var (_, _, errors) = validator.Validate(new PatternModel("prefix", "x"));

        errors!.Issues.Should().Equal(new ValidationIssue("Value", "Value must match pattern.", "Contract.Matches"));
    }

    /// <summary>PrecisionScale covers zero with trailing zeros and Length skips non-sequence values.</summary>
    [Fact]
    public void PrecisionScaleAndLength_CoverZeroAndUnsupportedValues()
    {
        var validator = new Inline<Box<decimal>>(r => r.For(x => x.Value)
            .PrecisionScale(1, 0, ignoreTrailingZeros: true)
            .Length(1, 2));

        validator.Validate(new Box<decimal>(0m)).IsSuccess.Should().BeTrue();
        validator.Validate(new Box<decimal>(10m)).IsSuccess.Should().BeFalse();
    }

    /// <summary>RuleFor supports static and parenthesized selector expressions.</summary>
    [Fact]
    public void RuleFor_ParsesStaticAndParenthesizedSelectors()
    {
        var validator = new Inline<StaticModel>(r =>
        {
            r.For(static x => x.Name).NotEmpty();
            r.For((x) => x.Code).NotEmpty();
        });

        var (_, _, errors) = validator.Validate(new StaticModel("", ""));

        errors!.Issues.Select(issue => issue.Field).Should().Equal("Name", "Code");
    }

    /// <summary>Condition and modifier null guards throw before validation.</summary>
    [Fact]
    public void RuleBuilders_RejectNullModifierAndConditionArguments()
    {
        var validator = new Inline<Box<int>>(r =>
        {
            r.For(x => x.Value).NotEmpty().Unless((_, _) => false).WithErrorCode("FIRST");
        });
        validator.Validate(new Box<int>(1)).IsSuccess.Should().BeTrue();

        Action nullCondition = () => _ = new Inline<Box<int>>(r => r.For(x => x.Value).Must(static _ => true).When((Func<Box<int>, bool>)null!));
        Action nullUnless = () => _ = new Inline<Box<int>>(r => r.For(x => x.Value).Must(static _ => true).Unless((Func<Box<int>, int, bool>)null!));
        Action nullValidator = () => _ = new Inline<Box<int>>(r => r.For(x => x.Value).SetValidator((IContractValidator<int>)null!));
        Action nullFactory = () => _ = new Inline<Box<int>>(r => r.For(x => x.Value).SetValidator((Func<IContractValidator<int>>)null!));
        nullCondition.Should().Throw<ArgumentNullException>();
        nullUnless.Should().Throw<ArgumentNullException>();
        nullValidator.Should().Throw<ArgumentNullException>();
        nullFactory.Should().Throw<ArgumentNullException>();
    }

    private sealed record Child(string? Name, int Age);
    private sealed record Parent(string? Name, Child? Child, string? Code);
    private sealed record ChildHost(Child? Child);
    private sealed record Item(string? Id);
    private sealed record CollectionModel(IEnumerable<Item?>? Items);
    private sealed record SequenceModel(IEnumerable<int>? Stream, int Number);
    private sealed record Box<T>(T Value);
    private sealed record PatternModel(string? Value, string Prefix);
    private sealed record StaticModel(string? Name, string? Code);

    private static IEnumerable<int> Yield(int count)
    {
        for (int index = 0; index < count; index++)
        {
            yield return index;
        }
    }

    private sealed class InlineAsyncChild : ContractValidator<Child>
    {
        public InlineAsyncChild()
            => RuleFor(x => x.Name).MustAsync(static async (_, _) =>
            {
                await Task.Yield();
                return false;
            });
    }

    private sealed class AsyncChildValidator : IContractAsyncValidator<Child>
    {
        private readonly Action<CancellationToken> _observe;

        internal AsyncChildValidator(Action<CancellationToken> observe) => _observe = observe;

        public ValueTask<Result<Child, ValidationErrors>> ValidateAsync(Child instance, CancellationToken cancellationToken)
        {
            _observe(cancellationToken);
            return new(Result<Child, ValidationErrors>.Failure(new ValidationErrors(
                [new ValidationIssue("Name", "invalid", "AsyncChild")])));
        }
    }

    private sealed class LocalizedPatternValidator : ContractValidator<PatternModel>
    {
        public LocalizedPatternValidator()
        {
            MessageProvider = (code, template) => code == "Contract.Matches" ? "{PropertyName} must match pattern." : null;
            RuleFor(x => x.Value).Matches((model, _) => model.Prefix + ".*");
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
    }
}
