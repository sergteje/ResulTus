// Copyright (c) ResulTus. All rights reserved.

using FluentValidation;

namespace ResulTus.Validation.Tests;

/// <summary>
/// Tests for the multi-validator aggregation methods, which run every validator and merge their
/// issues without losing order, codes or duplicates.
/// </summary>
public class ValidateAllTests
{
    /// <summary>
    /// GIVEN an invalid object and two validators
    /// WHEN <c>ValidateAll</c> runs
    /// THEN it MUST run both validators and return the concatenation of their issues in validator
    /// order, preserving fields, messages, codes and duplicates.
    /// </summary>
    [Fact]
    public void ValidateAll_InvalidObject_ShouldAggregateEveryValidatorInOrder()
    {
        var customer = new Customer { Name = "", Age = 10 };
        IValidator<Customer>[] validators = [new CustomerValidator(), new TwoRuleValidator()];

        var (isSuccess, _, errors) = customer.ValidateAll(validators);

        isSuccess.Should().BeFalse();
        errors.Should().NotBeNull();

        var (_, _, firstErrors) = customer.Validate(new CustomerValidator());
        var (_, _, secondErrors) = customer.Validate(new TwoRuleValidator());
        var expected = firstErrors!.Issues.Concat(secondErrors!.Issues);

        errors!.Issues.Should().Equal(expected);
        errors.Issues.Should().Contain(i => i.Field == "Name" && i.Message == "first");
        errors.Issues.Should().Contain(i => i.Field == "Name" && i.Message == "second");
        errors.Issues.Should().OnlyContain(i => !string.IsNullOrWhiteSpace(i.Code));
    }

    /// <summary>
    /// GIVEN a valid object and two validators
    /// WHEN <c>ValidateAll</c> runs
    /// THEN it MUST return a success carrying the same instance.
    /// </summary>
    [Fact]
    public void ValidateAll_ValidObject_ShouldReturnSuccessWithSameInstance()
    {
        var customer = new Customer { Name = "Ada", Age = 36 };
        IValidator<Customer>[] validators = [new CustomerValidator(), new TwoRuleValidator()];

        var (isSuccess, value, errors) = customer.ValidateAll(validators);

        isSuccess.Should().BeTrue();
        value.Should().BeSameAs(customer);
        errors.Should().BeNull();
    }

    /// <summary>
    /// GIVEN no validators
    /// WHEN <c>ValidateAll</c> runs
    /// THEN it MUST succeed carrying the same instance, because there is nothing to violate.
    /// </summary>
    [Fact]
    public void ValidateAll_EmptyValidators_ShouldSucceedWithSameInstance()
    {
        var customer = new Customer { Name = "Ada", Age = 36 };

        var (isSuccess, value, errors) = customer.ValidateAll(Array.Empty<IValidator<Customer>>());

        isSuccess.Should().BeTrue();
        value.Should().BeSameAs(customer);
        errors.Should().BeNull();
    }

    /// <summary>
    /// GIVEN a validator with asynchronous rules
    /// WHEN <c>ValidateAll</c> runs synchronously
    /// THEN FluentValidation's refusal MUST surface rather than being swallowed.
    /// </summary>
    [Fact]
    public void ValidateAll_SyncWithAsyncValidator_ShouldThrow()
    {
        var act = () => new Customer { Name = "Ada", Age = 36 }
            .ValidateAll(new IValidator<Customer>[] { new AsyncCustomerValidator() });

        act.Should().Throw<AsyncValidatorInvokedSynchronouslyException>();
    }

    /// <summary>
    /// GIVEN null arguments or a null validator entry
    /// WHEN <c>ValidateAll</c> runs
    /// THEN null arguments MUST throw <see cref="ArgumentNullException"/> and a null entry MUST
    /// throw <see cref="ArgumentException"/> naming <c>validators</c>.
    /// </summary>
    [Fact]
    public void ValidateAll_NullArguments_ShouldThrow()
    {
        var customer = new Customer { Name = "Ada", Age = 36 };
        Customer? nullInstance = null;
        IEnumerable<IValidator<Customer>>? nullValidators = null;
        IValidator<Customer>[] withNull = [new CustomerValidator(), null!];

        Action nullInstanceAct = () => nullInstance!.ValidateAll(new IValidator<Customer>[] { new CustomerValidator() });
        Action nullValidatorsAct = () => customer.ValidateAll(nullValidators!);
        Action nullElementAct = () => customer.ValidateAll(withNull);

        nullInstanceAct.Should().Throw<ArgumentNullException>().WithParameterName("instance");
        nullValidatorsAct.Should().Throw<ArgumentNullException>().WithParameterName("validators");
        nullElementAct.Should().Throw<ArgumentException>().WithParameterName("validators");
    }

    /// <summary>
    /// GIVEN an invalid object and an asynchronous validator plus a synchronous one
    /// WHEN <c>ValidateAllAsync</c> runs
    /// THEN it MUST await every validator in order, aggregate their issues and forward the
    /// cancellation token to the asynchronous rule.
    /// </summary>
    [Fact]
    public async Task ValidateAllAsync_InvalidObject_ShouldAggregateInOrderAndForwardToken()
    {
        var customer = new Customer { Name = "taken", Age = 10 };
        using var source = new CancellationTokenSource();
        var validator = new AsyncCustomerValidator();
        IValidator<Customer>[] validators = [validator, new CustomerValidator()];

        var (isSuccess, _, errors) = await customer.ValidateAllAsync(validators, source.Token);

        isSuccess.Should().BeFalse();
        errors.Should().NotBeNull();
        validator.ObservedToken.Should().Be(source.Token);

        var (_, _, asyncErrors) = await customer.ValidateAsync(new AsyncCustomerValidator(), source.Token);
        var (_, _, secondErrors) = await customer.ValidateAsync(new CustomerValidator(), source.Token);
        var expected = asyncErrors!.Issues.Concat(secondErrors!.Issues);

        errors!.Issues.Should().Equal(expected);
        errors.Issues.Should().Contain(i => i.Field == "Name" && i.Message == "Name is already taken.");
        errors.Issues.Count(i => i.Message == "Age must be 18 or older.").Should().Be(2);
    }

    /// <summary>
    /// GIVEN a valid object
    /// WHEN <c>ValidateAllAsync</c> runs with validators and with an empty sequence
    /// THEN both MUST succeed carrying the same instance.
    /// </summary>
    [Fact]
    public async Task ValidateAllAsync_ValidObject_ShouldReturnSuccessWithSameInstance()
    {
        var customer = new Customer { Name = "Ada", Age = 36 };

        var (isSuccess, value, errors) = await customer.ValidateAllAsync(
            new IValidator<Customer>[] { new AsyncCustomerValidator(), new TwoRuleValidator() },
            TestContext.Current.CancellationToken);
        var (emptySuccess, emptyValue, emptyErrors) = await customer.ValidateAllAsync(
            Array.Empty<IValidator<Customer>>(),
            TestContext.Current.CancellationToken);

        isSuccess.Should().BeTrue();
        value.Should().BeSameAs(customer);
        errors.Should().BeNull();
        emptySuccess.Should().BeTrue();
        emptyValue.Should().BeSameAs(customer);
        emptyErrors.Should().BeNull();
    }

    /// <summary>
    /// GIVEN an already-cancelled token
    /// WHEN <c>ValidateAllAsync</c> runs against an asynchronous validator
    /// THEN cancellation MUST surface instead of becoming a validation failure.
    /// </summary>
    [Fact]
    public async Task ValidateAllAsync_WithCancelledToken_ShouldThrow()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        Func<Task> act = async () => await new Customer { Name = "Ada", Age = 36 }
            .ValidateAllAsync(new IValidator<Customer>[] { new AsyncCustomerValidator() }, source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>
    /// GIVEN null arguments or a null validator entry
    /// WHEN <c>ValidateAllAsync</c> runs
    /// THEN null arguments MUST throw <see cref="ArgumentNullException"/> and a null entry MUST
    /// throw <see cref="ArgumentException"/> naming <c>validators</c>.
    /// </summary>
    [Fact]
    public async Task ValidateAllAsync_NullArguments_ShouldThrow()
    {
        var customer = new Customer { Name = "Ada", Age = 36 };
        Customer? nullInstance = null;
        IEnumerable<IValidator<Customer>>? nullValidators = null;
        IValidator<Customer>[] withNull = [new CustomerValidator(), null!];

        Func<Task> nullInstanceAct = async () =>
            await nullInstance!.ValidateAllAsync(new IValidator<Customer>[] { new CustomerValidator() });
        Func<Task> nullValidatorsAct = async () => await customer.ValidateAllAsync(nullValidators!);
        Func<Task> nullElementAct = async () => await customer.ValidateAllAsync(withNull);

        await nullInstanceAct.Should().ThrowAsync<ArgumentNullException>().WithParameterName("instance");
        await nullValidatorsAct.Should().ThrowAsync<ArgumentNullException>().WithParameterName("validators");
        await nullElementAct.Should().ThrowAsync<ArgumentException>().WithParameterName("validators");
    }

    /// <summary>
    /// GIVEN an invalid object and an asynchronous validator plus a synchronous one
    /// WHEN <c>ValidateAllValueTaskAsync</c> runs
    /// THEN it MUST await every validator in order, aggregate their issues and forward the
    /// cancellation token to the asynchronous rule.
    /// </summary>
    [Fact]
    public async Task ValidateAllValueTaskAsync_InvalidObject_ShouldAggregateInOrderAndForwardToken()
    {
        var customer = new Customer { Name = "taken", Age = 10 };
        using var source = new CancellationTokenSource();
        var validator = new AsyncCustomerValidator();
        IValidator<Customer>[] validators = [validator, new CustomerValidator()];

        var (isSuccess, _, errors) = await customer.ValidateAllValueTaskAsync(validators, source.Token);

        isSuccess.Should().BeFalse();
        errors.Should().NotBeNull();
        validator.ObservedToken.Should().Be(source.Token);

        var (_, _, asyncErrors) = await customer.ValidateAsync(new AsyncCustomerValidator(), source.Token);
        var (_, _, secondErrors) = await customer.ValidateAsync(new CustomerValidator(), source.Token);
        var expected = asyncErrors!.Issues.Concat(secondErrors!.Issues);

        errors!.Issues.Should().Equal(expected);
        errors.Issues.Should().Contain(i => i.Field == "Name" && i.Message == "Name is already taken.");
        errors.Issues.Count(i => i.Message == "Age must be 18 or older.").Should().Be(2);
    }

    /// <summary>
    /// GIVEN a valid object
    /// WHEN <c>ValidateAllValueTaskAsync</c> runs with validators and with an empty sequence
    /// THEN both MUST succeed carrying the same instance.
    /// </summary>
    [Fact]
    public async Task ValidateAllValueTaskAsync_ValidObject_ShouldReturnSuccessWithSameInstance()
    {
        var customer = new Customer { Name = "Ada", Age = 36 };

        var (isSuccess, value, errors) = await customer.ValidateAllValueTaskAsync(
            new IValidator<Customer>[] { new AsyncCustomerValidator(), new TwoRuleValidator() },
            TestContext.Current.CancellationToken);
        var (emptySuccess, emptyValue, emptyErrors) = await customer.ValidateAllValueTaskAsync(
            Array.Empty<IValidator<Customer>>(),
            TestContext.Current.CancellationToken);

        isSuccess.Should().BeTrue();
        value.Should().BeSameAs(customer);
        errors.Should().BeNull();
        emptySuccess.Should().BeTrue();
        emptyValue.Should().BeSameAs(customer);
        emptyErrors.Should().BeNull();
    }

    /// <summary>
    /// GIVEN an already-cancelled token
    /// WHEN <c>ValidateAllValueTaskAsync</c> runs against an asynchronous validator
    /// THEN cancellation MUST surface instead of becoming a validation failure.
    /// </summary>
    [Fact]
    public async Task ValidateAllValueTaskAsync_WithCancelledToken_ShouldThrow()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        Func<Task> act = async () => await new Customer { Name = "Ada", Age = 36 }
            .ValidateAllValueTaskAsync(new IValidator<Customer>[] { new AsyncCustomerValidator() }, source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>
    /// GIVEN null arguments or a null validator entry
    /// WHEN <c>ValidateAllValueTaskAsync</c> runs
    /// THEN null arguments MUST throw <see cref="ArgumentNullException"/> and a null entry MUST
    /// throw <see cref="ArgumentException"/> naming <c>validators</c>.
    /// </summary>
    [Fact]
    public async Task ValidateAllValueTaskAsync_NullArguments_ShouldThrow()
    {
        var customer = new Customer { Name = "Ada", Age = 36 };
        Customer? nullInstance = null;
        IEnumerable<IValidator<Customer>>? nullValidators = null;
        IValidator<Customer>[] withNull = [new CustomerValidator(), null!];

        Func<Task> nullInstanceAct = async () =>
            await nullInstance!.ValidateAllValueTaskAsync(new IValidator<Customer>[] { new CustomerValidator() });
        Func<Task> nullValidatorsAct = async () => await customer.ValidateAllValueTaskAsync(nullValidators!);
        Func<Task> nullElementAct = async () => await customer.ValidateAllValueTaskAsync(withNull);

        await nullInstanceAct.Should().ThrowAsync<ArgumentNullException>().WithParameterName("instance");
        await nullValidatorsAct.Should().ThrowAsync<ArgumentNullException>().WithParameterName("validators");
        await nullElementAct.Should().ThrowAsync<ArgumentException>().WithParameterName("validators");
    }
}
