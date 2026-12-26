// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts.Mediator.Tests;

public sealed class CompositeContractValidatorTests
{
    private sealed record Request : IRequest<Result<int, ValidationErrors>>;

    private static Result<Request, ValidationErrors> Failure(string code)
        => Result<Request, ValidationErrors>.Failure(new ValidationErrors([new ValidationIssue("Name", "invalid", code)]));

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public async Task GivenFailures_WhenValidating_ThenPreservesOrderAndStopsAsConfigured(bool collect, int expected)
    {
        var calls = new List<int>();
        var validator = new CompositeContractValidator<Request>(
        [
            (request, token) => { calls.Add(1); return ValueTask.FromResult(Failure("A")); },
            (request, token) => { calls.Add(2); return ValueTask.FromResult(Failure("A")); },
        ], collect);

        var result = await validator.ValidateAsync(new Request(), TestContext.Current.CancellationToken);

        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Select(issue => issue.Code).Should().Equal(Enumerable.Repeat("A", expected));
        calls.Should().Equal(Enumerable.Range(1, expected));
    }

    [Fact]
    public async Task GivenNoValidators_WhenValidating_ThenSucceedsWithOriginalRequest()
    {
        var request = new Request();
        var validator = new CompositeContractValidator<Request>([]);
        var result = await validator.ValidateAsync(request, TestContext.Current.CancellationToken);
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task GivenCancellationAfterValidator_WhenValidating_ThenDoesNotInvokeNextValidator()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var calls = 0;
        var validator = new CompositeContractValidator<Request>(
        [
            (request, token) => { cancellation.Cancel(); return ValueTask.FromResult(Result<Request, ValidationErrors>.Success(request)); },
            (request, token) => { calls++; return ValueTask.FromResult(Result<Request, ValidationErrors>.Success(request)); },
        ]);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await validator.ValidateAsync(new Request(), cancellation.Token));
        calls.Should().Be(0);
    }

    [Fact]
    public async Task GivenCompositeInScope_WhenValidationFails_ThenMapsOnceAndSkipsHandler()
    {
        var mapCalls = 0;
        var handlerCalls = 0;
        var services = new ServiceCollection();
        services.AddScoped<IContractAsyncValidator<Request>>(_ => new CompositeContractValidator<Request>(
        [
            (request, token) => ValueTask.FromResult(Failure("A")),
            (request, token) => ValueTask.FromResult(Failure("B")),
        ], collectAll: true));
        services.AddSingleton<IContractValidationFailureMapper<Request, Result<int, ValidationErrors>>>(
            new Mapper(errors => { mapCalls++; return Result<int, ValidationErrors>.Failure(errors); }));
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Result<int, ValidationErrors>>(scope.ServiceProvider);
        var result = await behavior.Handle(new Request(), (_, _) =>
        {
            handlerCalls++;
            return ValueTask.FromResult(Result<int, ValidationErrors>.Success(1));
        }, TestContext.Current.CancellationToken);
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Select(issue => issue.Code).Should().Equal("A", "B");
        mapCalls.Should().Be(1);
        handlerCalls.Should().Be(0);
    }

    [Fact]
    public async Task GivenInvalidFailure_WhenValidating_ThenRejectsEmptyIssues()
    {
        var validator = new CompositeContractValidator<Request>(
        [
            (request, token) => ValueTask.FromResult(Result<Request, ValidationErrors>.Failure(new ValidationErrors([]))),
        ]);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await validator.ValidateAsync(new Request(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void GivenNullDelegateOrSequence_WhenConstructing_ThenThrows()
    {
        Assert.Throws<ArgumentNullException>(() => new CompositeContractValidator<Request>(null!));
        Assert.Throws<ArgumentNullException>(() => new CompositeContractValidator<Request>([null!]));
    }

    private sealed class Mapper(Func<ValidationErrors, Result<int, ValidationErrors>> map)
        : IContractValidationFailureMapper<Request, Result<int, ValidationErrors>>
    {
        public Result<int, ValidationErrors> Map(ValidationErrors errors) => map(errors);
    }
}
