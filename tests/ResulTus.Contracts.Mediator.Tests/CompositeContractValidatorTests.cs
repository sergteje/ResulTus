// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts.Mediator.Tests;

/// <summary>Exercises ordered request validation composition.</summary>
public sealed class CompositeContractValidatorTests
{
    private sealed record Request : IRequest<Result<int, ValidationErrors>>;

    private static Result<Request, ValidationErrors> Failure(string code)
        => Result<Request, ValidationErrors>.Failure(new ValidationErrors([new ValidationIssue("Name", "invalid", code)]));

    /// <summary>GivenFailures WhenValidating ThenPreservesOrderAndStopsAsConfigured.</summary>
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

    /// <summary>GivenNoValidators WhenValidating ThenSucceedsWithOriginalRequest.</summary>
    [Fact]
    public async Task GivenNoValidators_WhenValidating_ThenSucceedsWithOriginalRequest()
    {
        var request = new Request();
        var validator = new CompositeContractValidator<Request>([]);
        var result = await validator.ValidateAsync(request, TestContext.Current.CancellationToken);
        result.IsSuccess.Should().BeTrue();
    }

    /// <summary>Successful validators receive and return the original request.</summary>
    [Fact]
    public async Task GivenReplacementSuccess_WhenValidating_ThenPreservesOriginalRequest()
    {
        var original = new Request();
        var replacement = new Request();
        Request? seenBySecond = null;
        var validator = new CompositeContractValidator<Request>(
        [
            (_, _) => ValueTask.FromResult(Result<Request, ValidationErrors>.Success(replacement)),
            (request, _) =>
            {
                seenBySecond = request;
                return ValueTask.FromResult(Result<Request, ValidationErrors>.Success(request));
            },
        ]);

        var result = await validator.ValidateAsync(original, TestContext.Current.CancellationToken);

        seenBySecond.Should().BeSameAs(original);
        result.IsSuccess.Should().BeTrue();
        result.Match(value => value, _ => throw new InvalidOperationException()).Should().BeSameAs(original);
    }

    /// <summary>GivenCancellationAfterValidator WhenValidating ThenDoesNotInvokeNextValidator.</summary>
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

    /// <summary>GivenCompositeInScope WhenValidationFails ThenMapsOnceAndSkipsHandler.</summary>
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

    /// <summary>GivenInvalidFailure WhenValidating ThenRejectsEmptyIssues.</summary>
    [Fact]
    public async Task GivenInvalidFailure_WhenValidating_ThenRejectsEmptyIssues()
    {
        var validator = new CompositeContractValidator<Request>(
        [
            (request, token) => ValueTask.FromResult(Result<Request, ValidationErrors>.Failure(new ValidationErrors([]))),
        ]);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await validator.ValidateAsync(new Request(), TestContext.Current.CancellationToken));
    }

    /// <summary>GivenNullDelegateOrSequence WhenConstructing ThenThrows.</summary>
    [Fact]
    public void GivenNullDelegateOrSequence_WhenConstructing_ThenThrows()
    {
        Assert.Throws<ArgumentNullException>(() => new CompositeContractValidator<Request>(null!));
        Assert.Throws<ArgumentNullException>(() => new CompositeContractValidator<Request>([null!]));
    }

    /// <summary>GivenConcurrentScopes WhenValidating ThenUsesEachScopeDependency.</summary>
    [Fact]
    public async Task GivenConcurrentScopes_WhenValidating_ThenUsesEachScopeDependency()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopeCounter>();
        services.AddScoped<IContractAsyncValidator<Request>>(provider =>
        {
            var counter = provider.GetRequiredService<ScopeCounter>();
            return new CompositeContractValidator<Request>(
            [
                async (request, token) =>
                {
                    await Task.Yield();
                    token.ThrowIfCancellationRequested();
                    counter.Calls++;
                    return Result<Request, ValidationErrors>.Success(request);
                },
            ]);
        });
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();
        var token = TestContext.Current.CancellationToken;
        var firstValidator = first.ServiceProvider.GetRequiredService<IContractAsyncValidator<Request>>();
        var secondValidator = second.ServiceProvider.GetRequiredService<IContractAsyncValidator<Request>>();

        var results = await Task.WhenAll(
            firstValidator.ValidateAsync(new Request(), token).AsTask(),
            secondValidator.ValidateAsync(new Request(), token).AsTask());

        results.Should().OnlyContain(result => result.IsSuccess);
        first.ServiceProvider.GetRequiredService<ScopeCounter>().Calls.Should().Be(1);
        second.ServiceProvider.GetRequiredService<ScopeCounter>().Calls.Should().Be(1);
        first.ServiceProvider.GetRequiredService<ScopeCounter>().Should().NotBeSameAs(second.ServiceProvider.GetRequiredService<ScopeCounter>());
    }

    private sealed class ScopeCounter
    {
        public int Calls { get; set; }
    }

    private sealed class Mapper(Func<ValidationErrors, Result<int, ValidationErrors>> map)
        : IContractValidationFailureMapper<Request, Result<int, ValidationErrors>>
    {
        public Result<int, ValidationErrors> Map(ValidationErrors errors) => map(errors);
    }
}
