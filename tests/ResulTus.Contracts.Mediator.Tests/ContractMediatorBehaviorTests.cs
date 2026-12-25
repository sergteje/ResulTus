// Copyright (c) ResulTus. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Contracts.Mediator.Tests;

/// <summary>Behaviour and registration helpers of the optional Mediator integration.</summary>
public class ContractMediatorBehaviorTests
{
    private sealed class PlainRequest : IRequest<Result<string>>
    {
    }

    private sealed class ResultRequest : IRequest<Result<int>>
    {
    }

    private sealed class TypedRequest : IRequest<Result<int, ValidationErrors>>
    {
    }

    private sealed class TextRequest : IRequest<string>
    {
    }

    private sealed class StubValidator<T> : IContractValidator<T>
    {
        private readonly bool _valid;
        private readonly ValidationErrors? _errors;

        internal StubValidator(bool valid, ValidationErrors? errors = null)
        {
            _valid = valid;
            _errors = errors;
        }

        internal int Calls { get; private set; }

        public Result<T, ValidationErrors> Validate(T instance)
        {
            Calls++;
            return _valid
                ? Result<T, ValidationErrors>.Success(instance)
                : Result<T, ValidationErrors>.Failure(_errors ?? DefaultErrors());
        }

        private static ValidationErrors DefaultErrors()
            => new([new ValidationIssue("Field", "message", "CODE")]);
    }

    /// <summary>GIVEN no registered validator WHEN handled THEN the next step runs.</summary>
    [Fact]
    public async Task Behavior_ShouldPassThroughWhenNoValidatorRegistered()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        var behavior = new ContractValidationBehavior<PlainRequest, Result<string>>(provider);
        var calls = 0;

        var result = await behavior.Handle(
            new PlainRequest(),
            (_, _) =>
            {
                calls++;
                return new ValueTask<Result<string>>(Result<string>.Success("next"));
            },
            CancellationToken.None);

        calls.Should().Be(1);
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be("next");
    }

    /// <summary>GIVEN an invalid request WHEN handled THEN the next step is skipped and the failure returned.</summary>
    [Fact]
    public async Task Behavior_ShouldShortCircuitWhenValidatorFails()
    {
        var validator = new StubValidator<ResultRequest>(valid: false);
        using var provider = new ServiceCollection()
            .AddContractResultValidation<ResultRequest, int>(validator, "MY_CODE")
            .BuildServiceProvider();
        var behavior = new ContractValidationBehavior<ResultRequest, Result<int>>(provider);
        var calls = 0;

        var result = await behavior.Handle(
            new ResultRequest(),
            (_, _) =>
            {
                calls++;
                return new ValueTask<Result<int>>(Result<int>.Success(1));
            },
            CancellationToken.None);

        validator.Calls.Should().Be(1);
        calls.Should().Be(0);
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("MY_CODE");
    }

    /// <summary>GIVEN a valid request WHEN handled THEN the next step runs.</summary>
    [Fact]
    public async Task Behavior_ShouldCallNextWhenValidatorSucceeds()
    {
        var validator = new StubValidator<PlainRequest>(valid: true);
        using var provider = new ServiceCollection()
            .AddContractValidation<PlainRequest, Result<string>>(validator, errors => Result<string>.Failure(errors.ToError()))
            .BuildServiceProvider();
        var behavior = new ContractValidationBehavior<PlainRequest, Result<string>>(provider);
        var calls = 0;

        var result = await behavior.Handle(
            new PlainRequest(),
            (_, _) =>
            {
                calls++;
                return new ValueTask<Result<string>>(Result<string>.Success("handled"));
            },
            CancellationToken.None);

        validator.Calls.Should().Be(1);
        calls.Should().Be(1);
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be("handled");
    }

    /// <summary>GIVEN a validator without a mapper WHEN constructed THEN it fails clearly.</summary>
    [Fact]
    public void Behavior_ShouldThrowWhenValidatorHasNoMapper()
    {
        var validator = new StubValidator<PlainRequest>(valid: true);
        using var provider = new ServiceCollection()
            .AddSingleton<IContractValidator<PlainRequest>>(validator)
            .BuildServiceProvider();

        FluentActions.Invoking(() => new ContractValidationBehavior<PlainRequest, Result<string>>(provider))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*PlainRequest*")
            .WithMessage("*failure mapper*");

        FluentActions.Invoking(() => new ContractValidationBehavior<PlainRequest, Result<string>>(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN null arguments WHEN registering THEN each helper rejects them.</summary>
    [Fact]
    public void Registration_ShouldRejectNullArguments()
    {
        IServiceCollection services = new ServiceCollection();
        var plainValidator = new StubValidator<PlainRequest>(valid: true);
        var resultValidator = new StubValidator<ResultRequest>(valid: true);
        var typedValidator = new StubValidator<TypedRequest>(valid: true);

        FluentActions.Invoking(() => ContractValidationServiceCollectionExtensions.AddContractValidation<PlainRequest, Result<string>>(
                null!, plainValidator, errors => Result<string>.Failure(errors.ToError())))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddContractValidation<PlainRequest, Result<string>>(
                (IContractValidator<PlainRequest>)null!, errors => Result<string>.Failure(errors.ToError())))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddContractValidation<PlainRequest, Result<string>>(
                plainValidator, null!))
            .Should().Throw<ArgumentNullException>();

        FluentActions.Invoking(() => ContractValidationServiceCollectionExtensions.AddContractResultValidation<ResultRequest, int>(
                null!, resultValidator, "X"))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddContractResultValidation<ResultRequest, int>(
                (IContractValidator<ResultRequest>)null!, "X"))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddContractResultValidation<ResultRequest, int>(
                resultValidator, null!))
            .Should().Throw<ArgumentNullException>();

        FluentActions.Invoking(() => ContractValidationServiceCollectionExtensions.AddContractTypedResultValidation<TypedRequest, int>(
                null!, typedValidator))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddContractTypedResultValidation<TypedRequest, int>(
                (IContractValidator<TypedRequest>)null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN invalid input WHEN registering with the result helper THEN the error code applies.</summary>
    [Fact]
    public async Task AddContractResultValidation_ShouldMapToCoreResult()
    {
        var validator = new StubValidator<ResultRequest>(valid: false, new ValidationErrors(
            [new ValidationIssue("Name", "Name is required", "NAME")]));

        using var provider = new ServiceCollection()
            .AddContractResultValidation<ResultRequest, int>(validator)
            .BuildServiceProvider();
        var behavior = new ContractValidationBehavior<ResultRequest, Result<int>>(provider);

        var result = await behavior.Handle(
            new ResultRequest(),
            (_, _) => new ValueTask<Result<int>>(Result<int>.Success(9)),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Type.Should().Be(ErrorType.Validation);
        error.Code.Should().Be("Validation.Failed");
        error.Message.Should().Contain("1");
    }

    /// <summary>GIVEN the typed result helper WHEN invalid THEN every validation issue is preserved.</summary>
    [Fact]
    public async Task AddContractTypedResultValidation_ShouldPreserveErrors()
    {
        var errors = new ValidationErrors(
            [new ValidationIssue("Name", "Name is required", "REQ"), new ValidationIssue("Age", "Too young", "AGE")]);
        var validator = new StubValidator<TypedRequest>(valid: false, errors);

        using var provider = new ServiceCollection()
            .AddContractTypedResultValidation<TypedRequest, int>(validator)
            .BuildServiceProvider();
        var behavior = new ContractValidationBehavior<TypedRequest, Result<int, ValidationErrors>>(provider);

        var result = await behavior.Handle(
            new TypedRequest(),
            (_, _) => new ValueTask<Result<int, ValidationErrors>>(Result<int, ValidationErrors>.Success(7)),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var returned).Should().BeTrue();
        returned!.Issues.Should().Equal(errors.Issues);
    }

    /// <summary>GIVEN the general helper WHEN invalid THEN the supplied mapper builds any response type.</summary>
    [Fact]
    public async Task AddContractValidation_ShouldMapCustomResponse()
    {
        var validator = new StubValidator<TextRequest>(valid: false, new ValidationErrors(
            [new ValidationIssue("Name", "Required"), new ValidationIssue("Age", "Too young")]));

        using var provider = new ServiceCollection()
            .AddContractValidation<TextRequest, string>(validator, errors => "invalid:" + errors.Issues.Count)
            .BuildServiceProvider();
        var behavior = new ContractValidationBehavior<TextRequest, string>(provider);
        var calls = 0;

        var result = await behavior.Handle(
            new TextRequest(),
            (_, _) =>
            {
                calls++;
                return new ValueTask<string>("next");
            },
            CancellationToken.None);

        calls.Should().Be(0);
        result.Should().Be("invalid:2");
    }

    private sealed class MissingDetails : IContractValidator<ResultRequest>, IContractAsyncValidator<ResultRequest>
    {
        public Result<ResultRequest, ValidationErrors> Validate(ResultRequest instance) => default;

        public ValueTask<Result<ResultRequest, ValidationErrors>> ValidateAsync(
            ResultRequest instance, CancellationToken cancellationToken) => default;
    }

    /// <summary>A malformed failure cannot reach the business handler.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingDetails_ShouldStopPipeline(bool useAsync)
    {
        var validator = new MissingDetails();
        var services = new ServiceCollection();
        services.AddContractResultValidation<ResultRequest, int>((IContractValidator<ResultRequest>)validator);
        if (useAsync)
        {
            services.AddSingleton<IContractAsyncValidator<ResultRequest>>(validator);
        }

        using var provider = services.BuildServiceProvider();
        var behavior = new ContractValidationBehavior<ResultRequest, Result<int>>(provider);
        var calls = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await behavior.Handle(new ResultRequest(), (_, _) =>
                new ValueTask<Result<int>>(Result<int>.Success(++calls)), TestContext.Current.CancellationToken);
        });
        calls.Should().Be(0);
    }
}
