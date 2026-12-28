// Copyright (c) ResulTus. All rights reserved.

using System.Globalization;
using ResulTus.Validation;

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises per-execution context propagation through fluent child rules.</summary>
public sealed class NestedValidationContextTests
{
    /// <summary>Child rules receive the context and culture without sharing condition results across elements.</summary>
    [Fact]
    public void GivenNestedRules_WhenContextIsProvided_ThenPathsAndCultureArePreserved()
    {
        var validator = new OrderValidator();
        var order = new Order(new Line(12.5m), [new Line(0), new Line(15.5m), new Line(9m)]);
        var result = validator.ValidateWithContext(order, new ContractValidationContext<decimal>(10m, new CultureInfo("es-ES")));
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().Equal(
            new ValidationIssue("Single.Amount", "12,5", "Contract.MustWithContext"),
            new ValidationIssue("Lines[1].Amount", "15,5", "Contract.MustWithContext"));
        validator.ValidateWithContext(order, new ContractValidationContext<decimal>(20m)).IsSuccess.Should().BeTrue();
        Action missing = () => validator.Validate(order);
        missing.Should().Throw<InvalidOperationException>();
        Action wrong = () => validator.ValidateWithContext(order, new ContractValidationContext<int>(20));
        wrong.Should().Throw<InvalidOperationException>();
    }

    /// <summary>Parent rule selection does not suddenly select named child chains.</summary>
    [Fact]
    public void GivenNamedParentChain_WhenSelected_ThenDefaultChildRulesRun()
    {
        var validator = new NamedOrderValidator();
        var order = new Order(new Line(12m), []);
        validator.Validate(order).IsSuccess.Should().BeTrue();
        var result = validator.ValidateWithContext(order, new ContractValidationContext<decimal>(10m), "Import");
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Field.Should().Be("Single.Amount");
    }

    /// <summary>Overlapping asynchronous child rules keep independent caller data.</summary>
    [Fact]
    public async Task GivenConcurrentExecutions_WhenChildAwaits_ThenContextRemainsIsolated()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var count = 0;
        var validator = new AsyncOrderValidator(async (_, amount, context, _) =>
        {
            if (Interlocked.Increment(ref count) == 2)
                entered.TrySetResult();
            await release.Task;
            return amount <= context.Data;
        });
        var order = new Order(new Line(12.5m), []);
        var first = validator.ValidateAsyncWithContext(order,
            new ContractValidationContext<decimal>(10m, new CultureInfo("es-ES")), TestContext.Current.CancellationToken).AsTask();
        var second = validator.ValidateAsyncWithContext(order,
            new ContractValidationContext<decimal>(20m), TestContext.Current.CancellationToken).AsTask();
        try { entered.Task.IsCompletedSuccessfully.Should().BeTrue(); }
        finally { release.TrySetResult(); }
        var failure = await first;
        failure.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Should().Be(
            new ValidationIssue("Single.Amount", "12,5", "Contract.MustAsyncWithContext"));
        (await second).IsSuccess.Should().BeTrue();
    }

    /// <summary>Cancellation from a nested asynchronous predicate propagates.</summary>
    [Fact]
    public async Task GivenChildCancellation_WhenAwaiting_ThenOriginalCancellationPropagates()
    {
        using var source = new CancellationTokenSource();
        var validator = new AsyncOrderValidator(async (_, _, _, _) =>
        {
            await Task.Yield();
            source.Cancel();
            return false;
        });
        Func<Task> run = () => validator.ValidateAsyncWithContext(new Order(new Line(1), []),
            new ContractValidationContext<decimal>(10m), source.Token).AsTask();
        (await run.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
    }

    private sealed record Line(decimal Amount);
    private sealed record Order(Line Single, Line[] Lines);

    private sealed class LineValidator : ContractValidator<Line>
    {
        public LineValidator()
        {
            RuleFor(x => x.Amount).MustWithContext<decimal>((_, value, context) => value <= context.Data)
                .WithMessage("{PropertyValue}");
            RuleSet("Import", () => RuleFor(x => x.Amount).Must(_ => false));
        }
    }

    private sealed class OrderValidator : ContractValidator<Order>
    {
        public OrderValidator()
        {
            RuleFor(x => x.Single).ChildRules(child => child.RuleFor(x => x.Amount)
                .MustWithContext<decimal>((_, value, context) => value <= context.Data).WithMessage("{PropertyValue}"));
            RuleForEach(x => x.Lines).ChildRules(child => child.When(x => x.Amount != 0, () =>
                child.RuleFor(x => x.Amount).MustWithContext<decimal>((_, value, context) => value <= context.Data)
                    .WithMessage("{PropertyValue}")));
        }
    }

    private sealed class NamedOrderValidator : ContractValidator<Order>
    {
        public NamedOrderValidator() => RuleSet("Import", () =>
            RuleFor(x => x.Single).SetValidator(() => new LineValidator()));
    }

    private sealed class AsyncLineValidator : ContractValidator<Line>
    {
        public AsyncLineValidator(Func<Line, decimal, ContractValidationContext<decimal>, CancellationToken, ValueTask<bool>> predicate)
            => RuleFor(x => x.Amount).MustAsyncWithContext(predicate).WithMessage("{PropertyValue}");
    }

    private sealed class AsyncOrderValidator : ContractValidator<Order>
    {
        public AsyncOrderValidator(Func<Line, decimal, ContractValidationContext<decimal>, CancellationToken, ValueTask<bool>> predicate)
            => RuleFor(x => x.Single).SetValidator(new AsyncLineValidator(predicate));
    }
}
