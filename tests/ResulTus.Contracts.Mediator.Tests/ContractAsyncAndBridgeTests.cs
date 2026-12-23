// Copyright (c) ResulTus. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Contracts.Mediator.Tests;

/// <summary>
/// Tests for asynchronous validators, the generic typed-result failure bridge and DI-constructed
/// validator registration.
/// </summary>
public class ContractAsyncAndBridgeTests
{
    private sealed record CreateThing : IRequest<Result<int, AppError>>;

    private sealed record DiRequest : IRequest<Result<int, AppError>>;

    private sealed record AsyncDiRequest : IRequest<Result<int, AppError>>;

    private sealed record AsyncResultRequest : IRequest<Result<int>>;

    private sealed record AsyncTypedRequest : IRequest<Result<int, ValidationErrors>>;

    private sealed record AppError(string Code, ValidationErrors? Errors = null);

    private sealed class SyncCreateValidation : IContractValidator<CreateThing>
    {
        private readonly bool _valid;
        private readonly ValidationErrors _errors;

        internal SyncCreateValidation(bool valid, ValidationErrors errors)
        {
            _valid = valid;
            _errors = errors;
        }

        public Result<CreateThing, ValidationErrors> Validate(CreateThing instance)
            => _valid
                ? Result<CreateThing, ValidationErrors>.Success(instance)
                : Result<CreateThing, ValidationErrors>.Failure(_errors);
    }

    private sealed class AsyncCreateValidation : IContractAsyncValidator<CreateThing>
    {
        private readonly bool _valid;
        private readonly ValidationErrors _errors;

        internal AsyncCreateValidation(bool valid, ValidationErrors errors)
        {
            _valid = valid;
            _errors = errors;
        }

        internal int AsyncCalls { get; private set; }

        internal CancellationToken LastToken { get; private set; }

        public async ValueTask<Result<CreateThing, ValidationErrors>> ValidateAsync(
            CreateThing instance,
            CancellationToken cancellationToken)
        {
            AsyncCalls++;
            LastToken = cancellationToken;
            await Task.Yield();
            return _valid
                ? Result<CreateThing, ValidationErrors>.Success(instance)
                : Result<CreateThing, ValidationErrors>.Failure(_errors);
        }
    }

    private sealed class RuleDependency
    {
        internal int Uses { get; set; }
    }

    private sealed class DiValidator : IContractValidator<DiRequest>
    {
        private readonly RuleDependency _dependency;

        public DiValidator(RuleDependency dependency) => _dependency = dependency;

        public Result<DiRequest, ValidationErrors> Validate(DiRequest instance)
        {
            _dependency.Uses++;
            return Result<DiRequest, ValidationErrors>.Failure(
                new ValidationErrors([new ValidationIssue("Name", "invalid", "DI")]));
        }
    }

    private sealed class AsyncDiValidator : IContractAsyncValidator<AsyncDiRequest>
    {
        private readonly RuleDependency _dependency;

        public AsyncDiValidator(RuleDependency dependency) => _dependency = dependency;

        public ValueTask<Result<AsyncDiRequest, ValidationErrors>> ValidateAsync(
            AsyncDiRequest instance,
            CancellationToken cancellationToken)
        {
            _dependency.Uses++;
            return new ValueTask<Result<AsyncDiRequest, ValidationErrors>>(
                Result<AsyncDiRequest, ValidationErrors>.Failure(
                    new ValidationErrors([new ValidationIssue("Name", "invalid async", "DI_ASYNC")])));
        }
    }

    private sealed class AsyncResultValidator : IContractAsyncValidator<AsyncResultRequest>
    {
        private readonly ValidationErrors _errors;

        internal AsyncResultValidator(ValidationErrors errors) => _errors = errors;

        public ValueTask<Result<AsyncResultRequest, ValidationErrors>> ValidateAsync(
            AsyncResultRequest instance,
            CancellationToken cancellationToken)
            => new(Result<AsyncResultRequest, ValidationErrors>.Failure(_errors));
    }

    private sealed class AsyncTypedValidator : IContractAsyncValidator<AsyncTypedRequest>
    {
        private readonly ValidationErrors _errors;

        internal AsyncTypedValidator(ValidationErrors errors) => _errors = errors;

        public ValueTask<Result<AsyncTypedRequest, ValidationErrors>> ValidateAsync(
            AsyncTypedRequest instance,
            CancellationToken cancellationToken)
            => new(Result<AsyncTypedRequest, ValidationErrors>.Failure(_errors));
    }

    private sealed class NotAValidator
    {
    }

    /// <summary>
    /// GIVEN an asynchronous validator registered through the generic typed-result bridge
    /// WHEN the behavior handles a failure
    /// THEN it MUST await the validator with the pipeline token, skip the handler and map the
    /// collected errors through the consumer factory.
    /// </summary>
    [Fact]
    public async Task AsyncValidator_ShouldShortCircuitAndMapThroughConsumerErrorFactory()
    {
        var errors = new ValidationErrors([new ValidationIssue("Name", "required", "Contract.Required")]);
        var validator = new AsyncCreateValidation(valid: false, errors);
        using var provider = new ServiceCollection()
            .AddContractTypedResultValidation<CreateThing, int, AppError>(
                validator,
                validationErrors => new AppError("REQUEST_INVALID", validationErrors))
            .BuildServiceProvider();
        var behavior = new ContractValidationBehavior<CreateThing, Result<int, AppError>>(provider);
        using var cancellation = new CancellationTokenSource();
        var nextCalls = 0;

        var result = await behavior.Handle(
            new CreateThing(),
            (_, _) =>
            {
                nextCalls++;
                return new ValueTask<Result<int, AppError>>(Result<int, AppError>.Success(1));
            },
            cancellation.Token);

        validator.AsyncCalls.Should().Be(1);
        validator.LastToken.Should().Be(cancellation.Token);
        nextCalls.Should().Be(0);
        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error!.Code.Should().Be("REQUEST_INVALID");
        error.Errors.Should().BeSameAs(errors);

        var valid = new AsyncCreateValidation(valid: true, errors);
        using var validProvider = new ServiceCollection()
            .AddContractTypedResultValidation<CreateThing, int, AppError>(
                valid,
                validationErrors => new AppError("REQUEST_INVALID", validationErrors))
            .BuildServiceProvider();
        var validBehavior = new ContractValidationBehavior<CreateThing, Result<int, AppError>>(validProvider);
        var success = await validBehavior.Handle(
            new CreateThing(),
            (_, _) =>
            {
                nextCalls++;
                return new ValueTask<Result<int, AppError>>(Result<int, AppError>.Success(42));
            },
            CancellationToken.None);

        nextCalls.Should().Be(1);
        success.TryGetValue(out var successValue).Should().BeTrue();
        successValue.Should().Be(42);
    }

    /// <summary>
    /// GIVEN a synchronous validator registered through the generic typed-result bridge
    /// WHEN the behavior handles an invalid request
    /// THEN it MUST map the errors through the consumer factory without calling the handler.
    /// </summary>
    [Fact]
    public async Task SyncValidator_ShouldMapThroughTypedErrorFactory()
    {
        var errors = new ValidationErrors([new ValidationIssue("Name", "required")]);
        var validator = new SyncCreateValidation(valid: false, errors);
        using var provider = new ServiceCollection()
            .AddContractTypedResultValidation<CreateThing, int, AppError>(
                validator,
                validationErrors => new AppError("INVALID", validationErrors))
            .BuildServiceProvider();
        var behavior = new ContractValidationBehavior<CreateThing, Result<int, AppError>>(provider);
        var nextCalls = 0;

        var result = await behavior.Handle(
            new CreateThing(),
            (_, _) =>
            {
                nextCalls++;
                return new ValueTask<Result<int, AppError>>(Result<int, AppError>.Success(1));
            },
            CancellationToken.None);

        nextCalls.Should().Be(0);
        result.TryGetError(out var error).Should().BeTrue();
        error!.Code.Should().Be("INVALID");
        error.Errors.Should().BeSameAs(errors);
    }

    /// <summary>
    /// GIVEN sync and async validator types with constructor dependencies
    /// WHEN they are registered through the DI validator-type helpers
    /// THEN the container MUST construct them, resolve their rules and detect the interface they
    /// implement when the behavior runs.
    /// </summary>
    [Fact]
    public async Task DiValidatorRegistrations_ShouldResolveDependenciesAndMapFailures()
    {
        var dependency = new RuleDependency();
        var services = new ServiceCollection();
        services.AddSingleton(dependency);
        services.AddContractTypedResultValidation<DiRequest, int, AppError, DiValidator>(
            errors => new AppError("DI", errors));
        services.AddContractTypedResultValidation<AsyncDiRequest, int, AppError, AsyncDiValidator>(
            errors => new AppError("DI_ASYNC", errors));

        using var provider = services.BuildServiceProvider();
        var syncBehavior = new ContractValidationBehavior<DiRequest, Result<int, AppError>>(provider);
        var asyncBehavior = new ContractValidationBehavior<AsyncDiRequest, Result<int, AppError>>(provider);
        var nextCalls = 0;

        var syncResult = await syncBehavior.Handle(
            new DiRequest(),
            (_, _) =>
            {
                nextCalls++;
                return new ValueTask<Result<int, AppError>>(Result<int, AppError>.Success(1));
            },
            CancellationToken.None);
        var asyncResult = await asyncBehavior.Handle(
            new AsyncDiRequest(),
            (_, _) =>
            {
                nextCalls++;
                return new ValueTask<Result<int, AppError>>(Result<int, AppError>.Success(1));
            },
            CancellationToken.None);

        nextCalls.Should().Be(0);
        dependency.Uses.Should().Be(2);
        syncResult.TryGetError(out var syncError).Should().BeTrue();
        syncError!.Code.Should().Be("DI");
        asyncResult.TryGetError(out var asyncError).Should().BeTrue();
        asyncError!.Code.Should().Be("DI_ASYNC");
    }

    /// <summary>
    /// GIVEN async validators registered through the result helpers and a DI validator registered
    /// through the generic response helper
    /// WHEN the behaviors handle invalid requests
    /// THEN every helper MUST register its validator and mapper and short-circuit the handler.
    /// </summary>
    [Fact]
    public async Task AsyncResultHelpersAndGenericDiRegistration_ShouldMapFailures()
    {
        var errors = new ValidationErrors([new ValidationIssue("Name", "required", "Contract.Required")]);
        var dependency = new RuleDependency();
        var services = new ServiceCollection();
        services.AddSingleton(dependency);
        services.AddContractResultValidation<AsyncResultRequest, int>(
            new AsyncResultValidator(errors),
            "ASYNC_CODE");
        services.AddContractTypedResultValidation<AsyncTypedRequest, int>(
            new AsyncTypedValidator(errors));
        services.AddContractValidation<DiRequest, Result<int, AppError>, DiValidator>(
            validationErrors => Result<int, AppError>.Failure(new AppError("DI_GENERIC", validationErrors)));

        using var provider = services.BuildServiceProvider();
        var resultBehavior = new ContractValidationBehavior<AsyncResultRequest, Result<int>>(provider);
        var typedBehavior = new ContractValidationBehavior<AsyncTypedRequest, Result<int, ValidationErrors>>(provider);
        var genericBehavior = new ContractValidationBehavior<DiRequest, Result<int, AppError>>(provider);
        var nextCalls = 0;
        RequestHandlerDelegate<AsyncResultRequest, Result<int>> resultNext = (_, _) =>
        {
            nextCalls++;
            return new ValueTask<Result<int>>(Result<int>.Success(1));
        };
        RequestHandlerDelegate<AsyncTypedRequest, Result<int, ValidationErrors>> typedNext = (_, _) =>
        {
            nextCalls++;
            return new ValueTask<Result<int, ValidationErrors>>(Result<int, ValidationErrors>.Success(1));
        };
        RequestHandlerDelegate<DiRequest, Result<int, AppError>> genericNext = (_, _) =>
        {
            nextCalls++;
            return new ValueTask<Result<int, AppError>>(Result<int, AppError>.Success(1));
        };

        var result = await resultBehavior.Handle(new AsyncResultRequest(), resultNext, CancellationToken.None);
        var typed = await typedBehavior.Handle(new AsyncTypedRequest(), typedNext, CancellationToken.None);
        var generic = await genericBehavior.Handle(new DiRequest(), genericNext, CancellationToken.None);

        nextCalls.Should().Be(0);
        result.TryGetError(out var resultError).Should().BeTrue();
        resultError!.Code.Should().Be("ASYNC_CODE");
        typed.TryGetError(out var typedError).Should().BeTrue();
        typedError.Should().BeSameAs(errors);
        generic.TryGetError(out var genericError).Should().BeTrue();
        genericError!.Code.Should().Be("DI_GENERIC");
        genericError.Errors.Should().NotBeNull();
    }

    /// <summary>
    /// GIVEN a validator type that implements neither validator interface
    /// WHEN it is registered through the DI validator-type helper
    /// THEN registration MUST throw <see cref="InvalidOperationException"/> naming the type.
    /// </summary>
    [Fact]
    public void DiValidatorRegistration_WithWrongType_ShouldThrow()
    {
        var services = new ServiceCollection();

        FluentActions.Invoking(() => services.AddContractValidation<DiRequest, string, NotAValidator>(
                errors => errors.Issues.Count.ToString()))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*NotAValidator*");
    }
}
