// Copyright (c) ResulTus. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;

namespace ResulTus.Contracts.Mediator.Tests;

/// <summary>Exercises explicit dependency-injection registration of fluent validators.</summary>
public sealed class FluentDiRegistrationTests
{
    private sealed record Request(string? Name) : IRequest<Result<int, AppError>>;

    private sealed record AppError(string Code, ValidationErrors? Errors = null);

    private sealed class Dependency
    {
        internal int Uses { get; set; }
    }

    private sealed class FluentValidator : ContractValidator<Request>
    {
        private readonly Dependency _dependency;

        public FluentValidator(Dependency dependency)
        {
            _dependency = dependency;
            RuleFor(x => x.Name).NotEmpty()
                .WithMessage(_ =>
                {
                    _dependency.Uses++;
                    return "Name is required";
                })
                .WithErrorCode("REQUEST.NAME");
        }
    }

    /// <summary>The existing DI validator-type helper constructs the fluent validator with its dependency.</summary>
    [Fact]
    public async Task FluentValidator_ShouldBeConstructedByDiAndShortCircuitTheMediator()
    {
        var dependency = new Dependency();
        var services = new ServiceCollection();
        services.AddSingleton(dependency);
        services.AddContractTypedResultValidation<Request, int, AppError, FluentValidator>(
            errors => new AppError("REQUEST_INVALID", errors));
        using var provider = services.BuildServiceProvider();
        var behavior = new ContractValidationBehavior<Request, Result<int, AppError>>(provider);
        var nextCalls = 0;

        var result = await behavior.Handle(
            new Request(""),
            (_, _) =>
            {
                nextCalls++;
                return new ValueTask<Result<int, AppError>>(Result<int, AppError>.Success(1));
            },
            CancellationToken.None);

        nextCalls.Should().Be(0);
        dependency.Uses.Should().Be(1);
        result.TryGetError(out var error).Should().BeTrue();
        error!.Code.Should().Be("REQUEST_INVALID");
        error.Errors!.Issues.Should().Equal(new ValidationIssue("Name", "Name is required", "REQUEST.NAME"));
    }
}
