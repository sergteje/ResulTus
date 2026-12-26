// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using ResulTus.Validation;

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises opt-in fluent rules with per-execution caller data and culture.</summary>
public sealed class ContractValidationContextTests
{
    /// <summary>Caller data controls selected rules and culture formats failures without changing codes.</summary>
    [Fact]
    public void GivenContextualRule_WhenContextChanges_ThenFailuresUseCallerDataAndCulture()
    {
        var validator = new AmountValidator();
        var model = new Amount(12.5m);
        var culture = new CultureInfo("es-ES");
        var spanish = new ContractValidationContext<decimal>(10m, culture);
        culture.NumberFormat.NumberDecimalSeparator = "!";
        var english = new ContractValidationContext<decimal>(10m, new CultureInfo("en-US"));

        validator.Validate(model).IsSuccess.Should().BeTrue();
        validator.ValidateWithContext(model, spanish).IsSuccess.Should().BeTrue();
        validator.ValidateWithContext(model, new ContractValidationContext<decimal>(20m), "Limit")
            .IsSuccess.Should().BeTrue();
        GetIssue(validator.ValidateWithContext(model, spanish, "Limit"))
            .Should().Be(new ValidationIssue("Value", "Amount 12,5 exceeds limit.", "Amount.Limit"));
        GetIssue(validator.ValidateWithContext(model, english, "Limit"))
            .Should().Be(new ValidationIssue("Value", "Amount 12.5 exceeds limit.", "Amount.Limit"));
        spanish.Culture.IsReadOnly.Should().BeTrue();
    }

    /// <summary>Missing or incorrectly typed caller data cannot silently bypass a contextual rule.</summary>
    [Fact]
    public void GivenSelectedContextualRule_WhenContextIsAbsentOrWrong_ThenThrows()
    {
        var validator = new AmountValidator();
        var model = new Amount(15m);
        Action missing = () => validator.Validate(model, "Limit");
        Action wrong = () => validator.ValidateWithContext(model, new ContractValidationContext<int>(20), "Limit");
        Action absent = () => validator.ValidateWithContext(model, (ContractValidationContext<decimal>)null!);
        missing.Should().Throw<InvalidOperationException>();
        wrong.Should().Throw<InvalidOperationException>();
        absent.Should().Throw<ArgumentNullException>();
    }

    /// <summary>Concurrent calls on the same validator retain their own caller data across awaits.</summary>
    [Fact]
    public async Task GivenSharedValidator_WhenCallsOverlap_ThenContextRemainsIsolated()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var count = 0;
        var validator = new AsyncAmountValidator(async (model, value, context, _) =>
        {
            if (Interlocked.Increment(ref count) == 2)
            {
                entered.TrySetResult();
            }

            await release.Task;
            return model.Value == value && value <= context.Data;
        });
        var model = new Amount(12.5m);
        var first = validator.ValidateAsyncWithContext(model,
            new ContractValidationContext<decimal>(10m, new CultureInfo("es-ES")), CancellationToken.None).AsTask();
        var second = validator.ValidateAsyncWithContext(model,
            new ContractValidationContext<decimal>(20m, new CultureInfo("en-US")), CancellationToken.None).AsTask();
        try
        {
            entered.Task.IsCompletedSuccessfully.Should().BeTrue();
        }
        finally
        {
            release.TrySetResult();
        }

        GetIssue(await first).Should().Be(new ValidationIssue("Value", "12,5", "Contract.MustAsyncWithContext"));
        (await second).IsSuccess.Should().BeTrue();
    }

    /// <summary>The wrapper observes cancellation even when an asynchronous contextual predicate ignores its token.</summary>
    [Fact]
    public async Task GivenUncooperativeRule_WhenCancelled_ThenCancellationPropagates()
    {
        using var source = new CancellationTokenSource();
        var validator = new AsyncAmountValidator(async (_, _, _, _) =>
        {
            await Task.Yield();
            source.Cancel();
            return false;
        });
        Func<Task> run = () => validator.ValidateAsyncWithContext(new Amount(1),
            new ContractValidationContext<decimal>(10m), source.Token).AsTask();
        await run.Should().ThrowAsync<OperationCanceledException>();
        Action sync = () => validator.ValidateWithContext(new Amount(1), new ContractValidationContext<decimal>(10m));
        sync.Should().Throw<InvalidOperationException>();
    }

    /// <summary>Conditional rules, cascade and declaration order keep their ordinary semantics.</summary>
    [Fact]
    public void GivenContextualRules_WhenConditionOrCascadeSkipsRules_ThenOnlyExpectedFailureRemains()
    {
        var validator = new CascadeAmountValidator();
        GetIssue(validator.ValidateWithContext(new Amount(1), new ContractValidationContext<decimal>(0)))
            .Should().Be(new ValidationIssue("Value", "'Value' is invalid.", "Contract.MustWithContext"));
        validator.Validate(new Amount(0)).IsSuccess.Should().BeTrue();
    }

    /// <summary>A pre-cancelled execution never invokes the contextual predicate.</summary>
    [Fact]
    public async Task GivenCancelledToken_WhenValidationStarts_ThenRuleIsNotInvoked()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var count = 0;
        var validator = new AsyncAmountValidator((_, _, _, _) =>
        {
            count++;
            return new(true);
        });
        Func<Task> run = () => validator.ValidateAsyncWithContext(new Amount(1),
            new ContractValidationContext<decimal>(10m), source.Token).AsTask();
        (await run.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        count.Should().Be(0);
    }

    private static ValidationIssue GetIssue(Result<Amount, ValidationErrors> result)
    {
        var (_, _, errors) = result;
        errors.Should().NotBeNull();
        errors!.Issues.Should().ContainSingle();
        return errors.Issues[0];
    }

    private sealed record Amount(decimal Value);

    private sealed class AmountValidator : ContractValidator<Amount>
    {
        public AmountValidator()
        {
            RuleFor(x => x.Value).GreaterThan(0);
            RuleSet("Limit", () => RuleFor(x => x.Value)
                .MustWithContext<decimal>((_, value, context) => value <= context.Data)
                .WithMessage("Amount {PropertyValue} exceeds limit.")
                .WithErrorCode("Amount.Limit"));
        }
    }

    private sealed class CascadeAmountValidator : ContractValidator<Amount>
    {
        public CascadeAmountValidator()
        {
            RuleFor(x => x.Value)
                .MustWithContext<decimal>((_, value, context) => value <= context.Data)
                .When(x => x.Value != 0)
                .Must(_ => throw new InvalidOperationException("The condition should skip this rule."))
                .When(x => x.Value != 0)
                .Cascade(CascadeMode.Stop);
        }
    }

    private sealed class AsyncAmountValidator : ContractValidator<Amount>
    {
        public AsyncAmountValidator(Func<Amount, decimal, ContractValidationContext<decimal>, CancellationToken,
            ValueTask<bool>> predicate)
        {
            RuleFor(x => x.Value).MustAsyncWithContext(predicate).WithMessage("{PropertyValue}");
        }
    }
}
