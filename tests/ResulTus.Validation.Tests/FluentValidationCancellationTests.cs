// Copyright (c) ResulTus. All rights reserved.

using FluentValidation;
using FluentValidation.Internal;
using FluentValidation.Results;

namespace ResulTus.Validation.Tests;

/// <summary>Exercises cancellation independently of FluentValidation's own cancellation checks.</summary>
public sealed class FluentValidationCancellationTests
{
    /// <summary>GIVEN an empty sequence WHEN cancellation is already requested THEN no enumeration runs.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task EmptyAggregation_WithCancelledToken_ShouldNotEnumerate(bool withOptions, bool valueTask)
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var enumerated = false;

        IEnumerable<IValidator<Customer>> Empty()
        {
            enumerated = true;
            yield break;
        }

        Func<Task> act = () => ValidateAllAsync(new Customer(), Empty(), withOptions, valueTask, source.Token);

        (await act.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        enumerated.Should().BeFalse();
    }

    /// <summary>GIVEN an empty sequence WHEN the caller is not cancelled THEN ordinary success is preserved.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task EmptyAggregation_ShouldReturnOriginalInstance(bool withOptions, bool valueTask)
    {
        var customer = new Customer();
        var (success, value, errors) = await ValidateAllAsync(customer, [], withOptions, valueTask,
            TestContext.Current.CancellationToken);

        success.Should().BeTrue();
        value.Should().BeSameAs(customer);
        errors.Should().BeNull();
    }

    /// <summary>GIVEN a cancelled token WHEN invoking a single validator THEN no validation or selection runs.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SingleValidation_WithCancelledToken_ShouldNotInvokeValidator(bool withOptions)
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var customer = new Customer();
        var validator = new CallbackValidator(_ => throw new InvalidOperationException("Validator must not run."));
        Func<Task> act = () => withOptions
            ? customer.ValidateWithOptionsAsync(validator, _ => throw new InvalidOperationException("Selection must not run."),
                cancellationToken: source.Token)
            : customer.ValidateAsync(validator, source.Token);

        (await act.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
    }

    /// <summary>GIVEN a single non-cooperative validator WHEN it cancels and returns THEN cancellation wins over its result.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task SingleValidation_CancellationDuringValidator_ShouldPropagate(bool withOptions, bool failure)
    {
        using var source = new CancellationTokenSource();
        var customer = new Customer();
        var validator = CancellingValidator(source, failure);
        Func<Task> act = () => withOptions
            ? customer.ValidateWithOptionsAsync(validator, _ => { }, cancellationToken: source.Token)
            : customer.ValidateAsync(validator, source.Token);

        (await act.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
    }

    /// <summary>GIVEN prior issues WHEN the final validator cancels and returns THEN no result or further enumeration occurs.</summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public async Task FinalValidatorCancellation_ShouldStopAggregation(bool withOptions, bool valueTask, bool failure)
    {
        using var source = new CancellationTokenSource();
        var advancedAfterCancellation = false;
        var disposed = false;

        IEnumerable<IValidator<Customer>> Validators()
        {
            try
            {
                yield return new CallbackValidator(_ => Task.FromResult(Verdict(failure: true)));
                yield return CancellingValidator(source, failure);
                advancedAfterCancellation = true;
            }
            finally
            {
                disposed = true;
            }
        }

        Func<Task> act = () => ValidateAllAsync(new Customer(), Validators(), withOptions, valueTask, source.Token);

        (await act.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        advancedAfterCancellation.Should().BeFalse();
        disposed.Should().BeTrue();
    }

    /// <summary>GIVEN a sequence that cancels on MoveNext WHEN it yields or ends THEN cancellation prevents normal completion.</summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public async Task EnumerationCancellation_ShouldPropagate(bool withOptions, bool valueTask, bool beforeYield)
    {
        using var source = new CancellationTokenSource();
        var calls = 0;
        var validator = new CallbackValidator(_ =>
        {
            calls++;
            return Task.FromResult(Verdict(failure: false));
        });

        IEnumerable<IValidator<Customer>> Validators()
        {
            if (beforeYield)
            {
                source.Cancel();
            }

            yield return validator;

            if (!beforeYield)
            {
                source.Cancel();
            }
        }

        Func<Task> act = () => ValidateAllAsync(new Customer(), Validators(), withOptions, valueTask, source.Token);

        (await act.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        calls.Should().Be(beforeYield ? 0 : 1);
    }

    /// <summary>GIVEN a native selection callback that cancels WHEN validating asynchronously THEN no validator runs.</summary>
    [Fact]
    public async Task SelectionCancellation_ShouldStopSingleAndAggregateValidation()
    {
        var customer = new Customer();
        var validator = new CallbackValidator(_ => throw new InvalidOperationException("Validator must not run."));
        using var singleSource = new CancellationTokenSource();
        using var taskSource = new CancellationTokenSource();
        using var valueTaskSource = new CancellationTokenSource();
        Func<Task> single = () => customer.ValidateWithOptionsAsync(validator, _ => singleSource.Cancel(),
            cancellationToken: singleSource.Token);
        Func<Task> task = () => ValidateAllAsync(customer, [validator], true, false, taskSource.Token,
            _ => taskSource.Cancel());
        Func<Task> valueTask = () => ValidateAllAsync(customer, [validator], true, true, valueTaskSource.Token,
            _ => valueTaskSource.Cancel());

        (await single.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(singleSource.Token);
        (await task.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(taskSource.Token);
        (await valueTask.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(valueTaskSource.Token);
    }

    private static Task<Result<Customer, ValidationErrors>> ValidateAllAsync(Customer customer,
        IEnumerable<IValidator<Customer>> validators, bool withOptions, bool valueTask, CancellationToken token,
        Action<ValidationStrategy<Customer>>? options = null)
        => (withOptions, valueTask) switch
        {
            (false, false) => customer.ValidateAllAsync(validators, token),
            (false, true) => customer.ValidateAllValueTaskAsync(validators, token).AsTask(),
            (true, false) => customer.ValidateAllWithOptionsAsync(validators, options ?? (_ => { }), cancellationToken: token),
            (true, true) => customer.ValidateAllWithOptionsValueTaskAsync(validators, options ?? (_ => { }), cancellationToken: token).AsTask(),
        };

    private static IValidator<Customer> CancellingValidator(CancellationTokenSource source, bool failure)
        => new CallbackValidator(async token =>
        {
            token.Should().Be(source.Token);
            await Task.Yield();
            source.Cancel();
            return Verdict(failure);
        });

    private static ValidationResult Verdict(bool failure)
        => failure ? new([new ValidationFailure("Name", "Invalid")]) : new();

    // Deliberately non-cooperative test double: the callback controls the returned verdict regardless of its token.
    private sealed class CallbackValidator(Func<CancellationToken, Task<ValidationResult>> callback) : IValidator<Customer>
    {
        public ValidationResult Validate(Customer instance) => throw new NotSupportedException();

        public Task<ValidationResult> ValidateAsync(Customer instance, CancellationToken cancellation = default)
            => callback(cancellation);

        public ValidationResult Validate(IValidationContext context) => throw new NotSupportedException();

        public Task<ValidationResult> ValidateAsync(IValidationContext context, CancellationToken cancellation = default)
            => callback(cancellation);

        public IValidatorDescriptor CreateDescriptor() => throw new NotSupportedException();

        public bool CanValidateInstancesOfType(Type type) => type == typeof(Customer);
    }
}
