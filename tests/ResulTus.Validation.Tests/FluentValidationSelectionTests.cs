// Copyright (c) ResulTus. All rights reserved.

using FluentValidation;

namespace ResulTus.Validation.Tests;

/// <summary>Native selection and call-local data through the adapter.</summary>
public class FluentValidationSelectionTests
{
    /// <summary>GIVEN default and named rules WHEN selecting rulesets THEN only native selected rules run.</summary>
    [Fact]
    public void RuleSets_ShouldUseNativeSelectionAndPreserveDefault()
    {
        var customer = new Customer { Name = "", Age = 0 };
        var validator = new InlineValidator<Customer>();
        validator.RuleFor(x => x.Name).NotEmpty().WithMessage("default").WithErrorCode("DEFAULT");
        validator.RuleSet("create", () => validator.RuleFor(x => x.Age).GreaterThan(0)
            .WithMessage("create").WithErrorCode("CREATE"));
        validator.RuleSet("update", () => validator.RuleFor(x => x.Name).NotEmpty()
            .WithMessage("update").WithErrorCode("UPDATE"));

        var (_, _, original) = customer.Validate(validator);
        var (_, _, noOptions) = customer.ValidateWithOptions(validator, _ => { });
        var (_, _, selected) = customer.ValidateWithOptions(validator, options => options.IncludeRuleSets("create"));
        var (_, _, combined) = customer.ValidateWithOptions(validator,
            options => options.IncludeRuleSets("update").IncludeRulesNotInRuleSet());

        noOptions!.Issues.Should().Equal(original!.Issues);
        selected!.Issues.Should().Equal(new ValidationIssue("Age", "create", "CREATE"));
        combined!.Issues.Should().Equal(new ValidationIssue("Name", "default", "DEFAULT"),
            new ValidationIssue("Name", "update", "UPDATE"));
    }

    /// <summary>GIVEN default rules across properties WHEN selecting one member THEN duplicate issues stay ordered.</summary>
    [Fact]
    public void Properties_ShouldPreserveDuplicateFailuresAndCodes()
    {
        var validator = new InlineValidator<Customer>();
        validator.RuleFor(x => x.Name).NotEmpty().WithMessage("first").WithErrorCode("ONE");
        validator.RuleFor(x => x.Age).GreaterThan(0).WithMessage("age");
        validator.RuleFor(x => x.Name).NotEmpty().WithMessage("second").WithErrorCode("TWO");

        var (_, _, errors) = new Customer { Name = "", Age = 0 }
            .ValidateWithOptions(validator, options => options.IncludeProperties(x => x.Name));

        errors!.Issues.Should().Equal(new ValidationIssue("Name", "first", "ONE"),
            new ValidationIssue("Name", "second", "TWO"));
    }

    /// <summary>GIVEN reused validators WHEN aggregating THEN each receives a fresh copy of the input data.</summary>
    [Fact]
    public async Task ValidateAll_ShouldIsolateContextsAndPreserveOrderingAcrossEveryForm()
    {
        var validator = new InlineValidator<Customer>();
        validator.RuleFor(x => x.Name).Custom((_, context) =>
        {
            context.RootContextData.ContainsKey("visited").Should().BeFalse();
            var value = (string)context.RootContextData["value"];
            context.RootContextData["visited"] = true;
            context.RootContextData["value"] = "modified";
            context.AddFailure(value);
        });
        var customer = new Customer();
        IValidator<Customer>[] validators = [validator, validator];
        var firstData = new Dictionary<string, object> { ["value"] = "first" };
        var secondData = new Dictionary<string, object> { ["value"] = "second" };

        var (_, _, sync) = customer.ValidateAllWithOptions(validators, _ => { }, firstData);
        var (_, _, task) = await customer.ValidateAllWithOptionsAsync(validators, _ => { }, secondData,
            TestContext.Current.CancellationToken);
        var (_, _, valueTask) = await customer.ValidateAllWithOptionsValueTaskAsync(validators, _ => { },
            firstData, TestContext.Current.CancellationToken);
        var (_, _, single) = await customer.ValidateWithOptionsAsync(validator, _ => { }, secondData,
            TestContext.Current.CancellationToken);

        sync!.Issues.Select(issue => issue.Message).Should().Equal("first", "first");
        task!.Issues.Select(issue => issue.Message).Should().Equal("second", "second");
        valueTask!.Issues.Select(issue => issue.Message).Should().Equal("first", "first");
        single!.Issues.Select(issue => issue.Message).Should().Equal("second");
        firstData.Should().ContainSingle().Which.Value.Should().Be("first");
        secondData.Should().ContainSingle().Which.Value.Should().Be("second");
    }

    /// <summary>GIVEN two concurrent calls WHEN one validator is reused THEN their call data remain independent.</summary>
    [Fact]
    public async Task ConcurrentCalls_ShouldNotShareRootData()
    {
        var bothEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = 0;
        var validator = new InlineValidator<Customer>();
        validator.RuleFor(x => x.Name).CustomAsync(async (_, context, token) =>
        {
            if (Interlocked.Increment(ref entered) == 2)
                bothEntered.SetResult();

            await bothEntered.Task.WaitAsync(token);
            context.AddFailure((string)context.RootContextData["value"]);
        });
        var customer = new Customer();
        var token = TestContext.Current.CancellationToken;
        var first = customer.ValidateWithOptionsAsync(validator, _ => { },
            new Dictionary<string, object> { ["value"] = "first" }, token);
        var second = customer.ValidateWithOptionsAsync(validator, _ => { },
            new Dictionary<string, object> { ["value"] = "second" }, token);

        var results = await Task.WhenAll(first, second).WaitAsync(token);
        results[0].TryGetError(out var firstErrors).Should().BeTrue();
        results[1].TryGetError(out var secondErrors).Should().BeTrue();
        firstErrors!.Issues.Select(issue => issue.Message).Should().Equal("first");
        secondErrors!.Issues.Select(issue => issue.Message).Should().Equal("second");
    }

    /// <summary>GIVEN an async selected rule WHEN canceled THEN cancellation remains control flow.</summary>
    [Fact]
    public async Task AsyncSelection_ShouldForwardCancellationAndStopAggregation()
    {
        using var source = new CancellationTokenSource();
        var validator = new InlineValidator<Customer>();
        validator.RuleSet("async", () => validator.RuleFor(x => x.Name).MustAsync((_, token) =>
        {
            token.Should().Be(source.Token);
            source.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.FromResult(true);
        }));
        var never = new InlineValidator<Customer>();
        never.RuleSet("async", () => never.RuleFor(x => x.Name).Custom((_, _) =>
            throw new InvalidOperationException("unreachable")));
        var customer = new Customer { Name = "Ada" };

        var result = () => customer.ValidateAllWithOptionsAsync([validator, never],
            options => options.IncludeRuleSets("async"), cancellationToken: source.Token);

        await result.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>GIVEN an invalid instance WHEN native throwing is explicitly requested THEN failures propagate only for those calls.</summary>
    [Fact]
    public async Task Selection_ShouldPropagateNativeThrowOnFailuresOnlyWhenRequested()
    {
        var validator = new InlineValidator<Customer>();
        validator.RuleFor(x => x.Name).NotEmpty().WithMessage("expected failure");
        var customer = new Customer { Name = "" };
        IValidator<Customer>[] validators = [validator, validator];
        var token = TestContext.Current.CancellationToken;

        customer.Validate(validator).IsFailure.Should().BeTrue();
        customer.ValidateWithOptions(validator, _ => { }).IsFailure.Should().BeTrue();
        customer.ValidateAllWithOptions(validators, _ => { }).IsFailure.Should().BeTrue();
        (await customer.ValidateWithOptionsAsync(validator, _ => { }, cancellationToken: token))
            .IsFailure.Should().BeTrue();
        (await customer.ValidateAllWithOptionsAsync(validators, _ => { }, cancellationToken: token))
            .IsFailure.Should().BeTrue();
        (await customer.ValidateAllWithOptionsValueTaskAsync(validators, _ => { }, cancellationToken: token))
            .IsFailure.Should().BeTrue();

        var sync = () => customer.ValidateWithOptions(validator, options => options.ThrowOnFailures());
        sync.Should().Throw<global::FluentValidation.ValidationException>().Which.Errors
            .Should().ContainSingle(error => error.ErrorMessage == "expected failure");
        var all = () => customer.ValidateAllWithOptions(validators, options => options.ThrowOnFailures());
        all.Should().Throw<global::FluentValidation.ValidationException>().Which.Errors
            .Should().ContainSingle(error => error.ErrorMessage == "expected failure");
        var async = () => customer.ValidateWithOptionsAsync(validator, options => options.ThrowOnFailures(),
            cancellationToken: token);
        (await async.Should().ThrowAsync<global::FluentValidation.ValidationException>()).Which.Errors
            .Should().ContainSingle(error => error.ErrorMessage == "expected failure");
        var allTask = () => customer.ValidateAllWithOptionsAsync(validators, options => options.ThrowOnFailures(),
            cancellationToken: token);
        (await allTask.Should().ThrowAsync<global::FluentValidation.ValidationException>()).Which.Errors
            .Should().ContainSingle(error => error.ErrorMessage == "expected failure");
        var allValueTask = async () => await customer.ValidateAllWithOptionsValueTaskAsync(validators,
            options => options.ThrowOnFailures(), cancellationToken: token);
        (await allValueTask.Should().ThrowAsync<global::FluentValidation.ValidationException>()).Which.Errors
            .Should().ContainSingle(error => error.ErrorMessage == "expected failure");

        // The native opt-in is context-local, not a setting on the reused validator.
        customer.ValidateWithOptions(validator, _ => { }).IsFailure.Should().BeTrue();
    }

    /// <summary>GIVEN invalid adapter arguments WHEN invoking selection THEN all forms reject them.</summary>
    [Fact]
    public async Task NullArguments_ShouldBeRejected()
    {
        var customer = new Customer();
        var validator = new CustomerValidator();
        var sync = () => customer.ValidateWithOptions(validator, null!);
        var async = () => customer.ValidateWithOptionsAsync(validator, null!,
            cancellationToken: TestContext.Current.CancellationToken);
        var all = () => customer.ValidateAllWithOptions([validator], null!);
        var allTask = () => customer.ValidateAllWithOptionsAsync([validator], null!,
            cancellationToken: TestContext.Current.CancellationToken);
        var allValueTask = async () => await customer.ValidateAllWithOptionsValueTaskAsync([validator], null!,
            cancellationToken: TestContext.Current.CancellationToken);

        sync.Should().Throw<ArgumentNullException>();
        await async.Should().ThrowAsync<ArgumentNullException>();
        all.Should().Throw<ArgumentNullException>();
        await allTask.Should().ThrowAsync<ArgumentNullException>();
        await allValueTask.Should().ThrowAsync<ArgumentNullException>();
    }
}
