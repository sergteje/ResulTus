// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises cancellation boundaries around fluent validation callbacks.</summary>
public sealed class FluentConditionCancellationTests
{
    /// <summary>A final skipped condition cannot hide cancellation, including when earlier errors exist.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public async Task GivenFinalSkippingCondition_WhenItCancels_ThenCancellationPropagates(int kind, bool priorFailure)
    {
        using var source = new CancellationTokenSource();
        var validator = new ContractChildRuleBuilder<Model>();
        if (priorFailure)
        {
            validator.RuleFor(x => x.Other).Must(_ => false).Cascade(CascadeMode.Stop);
        }

        bool CancelAndSkip()
        {
            source.Cancel();
            return false;
        }

        switch (kind)
        {
            case 0:
                validator.RuleFor(x => x.Value).Must(_ => throw new InvalidOperationException())
                    .When(_ => CancelAndSkip());
                break;
            case 1:
                validator.RuleFor(x => x.Value).Must(_ => throw new InvalidOperationException())
                    .When((_, _) => CancelAndSkip());
                break;
            default:
                validator.When(_ => CancelAndSkip(), () => validator.RuleFor(x => x.Value)
                    .Must(_ => throw new InvalidOperationException()));
                break;
        }

        Func<Task> run = () => validator.ValidateAsyncWithContext(new Model(1, 0),
            new ContractValidationContext<int>(1), source.Token).AsTask();
        (await run.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
    }

    /// <summary>Cancellation in a true condition must stop the next configured predicate and rule.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task GivenConsecutiveConditions_WhenFirstCancelsAndAllows_ThenNoLaterCallbackRuns(int kind)
    {
        using var source = new CancellationTokenSource();
        var validator = new ContractChildRuleBuilder<Model>();
        bool CancelAndAllow()
        {
            source.Cancel();
            return true;
        }

        switch (kind)
        {
            case 0:
                validator.RuleFor(x => x.Value).Must(_ => throw new InvalidOperationException())
                    .When(_ => CancelAndAllow()).When(_ => throw new InvalidOperationException());
                break;
            case 1:
                validator.RuleFor(x => x.Value).Must(_ => throw new InvalidOperationException())
                    .When((_, _) => CancelAndAllow()).When((_, _) => throw new InvalidOperationException());
                break;
            default:
                validator.When(_ => CancelAndAllow(), () => validator.When(_ => throw new InvalidOperationException(),
                    () => validator.RuleFor(x => x.Value).Must(_ => throw new InvalidOperationException())));
                break;
        }

        Func<Task> run = () => validator.ValidateAsync(new Model(1, 0), source.Token).AsTask();
        (await run.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
    }

    /// <summary>Cancellation in a computed property getter must prevent the next callback.</summary>
    [Fact]
    public async Task GivenGetterWhichCancels_WhenPropertyIsRead_ThenRuleAndConditionAreNotInvoked()
    {
        using var source = new CancellationTokenSource();
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x =>
        {
            source.Cancel();
            return x.Value;
        }, propertyName: nameof(Model.Value)).Must(_ => throw new InvalidOperationException())
          .When((_, _) => throw new InvalidOperationException());

        Func<Task> run = () => validator.ValidateAsync(new Model(1, 0), source.Token).AsTask();
        (await run.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
    }

    /// <summary>Cancellation in a final failure-message callback must take precedence over a validation failure.</summary>
    [Fact]
    public async Task GivenFinalMessageWhichCancels_WhenRuleFails_ThenCancellationPropagates()
    {
        using var source = new CancellationTokenSource();
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.Value).Must(_ => false).WithMessage(_ =>
        {
            source.Cancel();
            return "Invalid.";
        }).Cascade(CascadeMode.Stop);

        Func<Task> run = () => validator.ValidateAsync(new Model(1, 0), source.Token).AsTask();
        (await run.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
    }

    /// <summary>Ordinary conditions remain lazy, ordered and cached for their validation scope.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void GivenRepeatedConditions_WhenNotCancelled_ThenTheyRemainOrderedAndCached(bool propertyCondition, bool firstResult)
    {
        var calls = new List<string>();
        var validator = new ContractChildRuleBuilder<Model>();
        var rule = validator.RuleFor(x => x.Value).Must(_ =>
        {
            calls.Add("rule");
            return true;
        });

        if (propertyCondition)
        {
            Func<Model, int, bool> condition = (_, _) =>
            {
                calls.Add("first");
                return firstResult;
            };
            rule.When(condition).When(condition).When((_, _) =>
            {
                calls.Add("second");
                return true;
            });
            rule.Must(_ =>
            {
                calls.Add("second rule");
                return true;
            }).When(condition).When((_, _) =>
            {
                calls.Add("third");
                return true;
            });
        }
        else
        {
            Func<Model, bool> condition = _ =>
            {
                calls.Add("first");
                return firstResult;
            };
            rule.When(condition).When(condition).When(_ =>
            {
                calls.Add("second");
                return true;
            });
            rule.Must(_ =>
            {
                calls.Add("second rule");
                return true;
            }).When(condition).When(_ =>
            {
                calls.Add("third");
                return true;
            });
        }

        string[] expected = firstResult ? ["first", "second", "rule", "third", "second rule"] : ["first"];
        validator.Validate(new Model(1, 0)).IsSuccess.Should().BeTrue();
        calls.Should().Equal(expected);
        calls.Clear();
        validator.Validate(new Model(1, 0)).IsSuccess.Should().BeTrue();
        calls.Should().Equal(expected);
    }

    /// <summary>Model conditions still execute before the getter and value conditions.</summary>
    [Fact]
    public void GivenMixedConditions_WhenNotCancelled_ThenModelAndValueOrderIsPreserved()
    {
        var calls = new List<string>();
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x =>
        {
            calls.Add("getter");
            return x.Value;
        }, propertyName: nameof(Model.Value)).Must(_ =>
        {
            calls.Add("rule");
            return true;
        }).When((_, _) =>
        {
            calls.Add("value");
            return true;
        }).When(_ =>
        {
            calls.Add("model");
            return true;
        });

        validator.Validate(new Model(1, 0)).IsSuccess.Should().BeTrue();
        calls.Should().Equal("model", "getter", "value", "rule");
    }

    /// <summary>Thrown predicates retain their identity and stop later conditions.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GivenThrowingConditions_WhenFirstThrows_ThenOriginalExceptionSurvives(bool propertyCondition)
    {
        var original = new FormatException("condition");
        var validator = new ContractChildRuleBuilder<Model>();
        var rule = validator.RuleFor(x => x.Value).Must(_ => throw new InvalidOperationException());
        if (propertyCondition)
        {
            rule.When((_, _) => throw original).When((_, _) => throw new InvalidOperationException());
        }
        else
        {
            rule.When(_ => throw original).When(_ => throw new InvalidOperationException());
        }

        Func<Task> run = () => validator.ValidateAsync(new Model(1, 0), CancellationToken.None).AsTask();
        (await run.Should().ThrowAsync<FormatException>()).Which.Should().BeSameAs(original);
    }

    private sealed record Model(int Value, int Other);
}
