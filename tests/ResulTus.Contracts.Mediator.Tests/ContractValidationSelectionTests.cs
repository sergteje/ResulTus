// Copyright (c) ResulTus. All rights reserved.

using System.Globalization;
using Response = ResulTus.Result<int, ResulTus.Validation.ValidationErrors>;

namespace ResulTus.Contracts.Mediator.Tests;

/// <summary>Exercises the optional typed selection in a real DI scope.</summary>
public sealed class ContractValidationSelectionTests
{
    /// <summary>Explicit RuleSets and paths override the default chains without mutating input lists.</summary>
    [Fact]
    public async Task SelectionSnapshotsNamesAndPaths()
    {
        string[] names = ["Create"];
        string[] paths = ["Amount"];
        var selection = ContractValidationSelection<Request>.Create(names, paths);
        names[0] = "Edit";
        paths[0] = "Name";
        var maps = 0;
        var calls = 0;
        using var provider = Services(new Rules(), new Selector((_, _) => new(selection)), () => maps++)
            .BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        var failure = await behavior.Handle(new Request("", 0), (_, _) => { calls++; return new(Response.Success(1)); }, TestContext.Current.CancellationToken);
        Codes(failure).Should().Equal("CREATE.AMOUNT");
        var success = await behavior.Handle(new Request("", 5), (_, _) => { calls++; return new(Response.Success(1)); }, TestContext.Current.CancellationToken);
        success.IsSuccess.Should().BeTrue();
        maps.Should().Be(1);
        calls.Should().Be(1);
    }

    /// <summary>A scoped provider keeps independent typed caller contexts and culture across overlapping calls.</summary>
    [Fact]
    public async Task ScopedContextsAndRuleSetsDoNotLeakAcrossRequests()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = 0;
        var validator = new ContextRules(async (_, amount, context, _) =>
        {
            if (Interlocked.Increment(ref entered) == 2)
                gate.TrySetResult();
            await gate.Task;
            return amount <= context.Data;
        });
        var services = Services(validator, null);
        services.AddScoped<ScopeOptions>(_ => new());
        services.AddScoped<IContractValidationSelector<Request, Response>>(provider =>
            new Selector((_, _) => new(ContractValidationSelection<Request>.CreateWithContext(
                provider.GetRequiredService<ScopeOptions>().Context!, ["Edit"], ["Amount"]))));
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        firstScope.ServiceProvider.GetRequiredService<ScopeOptions>().Context = new(10m, new CultureInfo("es-ES"));
        secondScope.ServiceProvider.GetRequiredService<ScopeOptions>().Context = new(15m, new CultureInfo("en-US"));
        var firstBehavior = new ContractValidationBehavior<Request, Response>(firstScope.ServiceProvider);
        var secondBehavior = new ContractValidationBehavior<Request, Response>(secondScope.ServiceProvider);
        var first = firstBehavior.Handle(new Request("", 12.5m), Next, TestContext.Current.CancellationToken).AsTask();
        var second = secondBehavior.Handle(new Request("", 12.5m), Next, TestContext.Current.CancellationToken).AsTask();
        try { entered.Should().Be(2); }
        finally { gate.TrySetResult(); }
        var failure = await first;
        failure.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Should().Be(new ValidationIssue("Amount", "12,5", "EDIT.AMOUNT"));
        (await second).IsSuccess.Should().BeTrue();
        var third = await secondBehavior.Handle(new Request("", 17.5m), Next, TestContext.Current.CancellationToken);
        third.TryGetError(out var thirdErrors).Should().BeTrue();
        thirdErrors!.Issues.Should().ContainSingle().Which.Message.Should().Be("17.5");
    }

    /// <summary>No validator bypasses even construction of a scoped selector.</summary>
    [Fact]
    public async Task NoValidatorDoesNotResolveSelector()
    {
        var services = new ServiceCollection()
            .AddScoped<IContractValidationSelector<Request, Response>>(_ => throw new InvalidOperationException("Selector should not be resolved."));
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        (await behavior.Handle(new Request("", 0), Next, TestContext.Current.CancellationToken)).IsSuccess.Should().BeTrue();
    }

    /// <summary>Missing selector and explicit null retain ordinary validator rules.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DefaultSelectionKeepsOrdinaryRules(bool registerNull)
    {
        var selector = registerNull ? new Selector((_, _) => new((ContractValidationSelection<Request>?)null)) : null;
        using var provider = Services(new Rules(), selector).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        Codes(await behavior.Handle(new Request("", 0), Next, TestContext.Current.CancellationToken)).Should().Equal("DEFAULT.NAME");
    }

    /// <summary>A legacy validator can explicitly retain its ordinary behavior.</summary>
    [Fact]
    public async Task LegacyValidatorWithNullSelectionRunsNormally()
    {
        var calls = 0;
        var selector = new Selector((_, _) => new((ContractValidationSelection<Request>?)null));
        using var provider = Services(new LegacyAsync(() => calls++), selector).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        (await behavior.Handle(new Request("", 0), Next, TestContext.Current.CancellationToken)).IsSuccess.Should().BeTrue();
        calls.Should().Be(1);
    }

    /// <summary>Malformed and unresolved selected paths remain structured validation failures.</summary>
    [Theory]
    [InlineData("Amount[", "Contract.SelectionInvalid")]
    [InlineData("Missing", "Contract.SelectionNotFound")]
    public async Task InvalidSelectedPathsAreMappedWithoutHandling(string path, string code)
    {
        var maps = 0;
        var handlers = 0;
        using var provider = Services(new Rules(), new Selector((_, _) =>
            new(ContractValidationSelection<Request>.Create(["Create"], [path]))), () => maps++).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        var result = await behavior.Handle(new Request("ok", 1), (_, _) =>
        {
            handlers++;
            return new(Response.Success(1));
        }, TestContext.Current.CancellationToken);
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Code.Should().Be(code);
        errors.Issues[0].Field.Should().Be(path);
        maps.Should().Be(1);
        handlers.Should().Be(0);
    }

    /// <summary>Unknown nonblank RuleSets follow fluent Contracts semantics, selecting no chains.</summary>
    [Fact]
    public async Task UnknownRuleSetRetainsFluentSemantics()
    {
        using var provider = Services(new Rules(), new Selector((_, _) =>
            new(ContractValidationSelection<Request>.Create(["Unknown"])))).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        (await behavior.Handle(new Request("", 0), Next, TestContext.Current.CancellationToken)).IsSuccess.Should().BeTrue();
    }

    /// <summary>Async winner has precedence and unsupported selection never falls back to another validator.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LegacyWinnerFailsClearlyBeforeAnyValidation(bool useComposite)
    {
        var calls = 0;
        IContractAsyncValidator<Request> legacy = useComposite
            ? new CompositeContractValidator<Request>([(_, _) => { calls++; return new(Result<Request, ValidationErrors>.Success(new("", 0))); }])
            : new LegacyAsync(() => calls++);
        var services = Services(legacy, new Selector((_, _) => new(ContractValidationSelection<Request>.Create(["Create"]))));
        services.AddSingleton<IContractValidator<Request>>(new Rules());
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await behavior.Handle(new Request("ok", 1), (_, _) => { calls++; return new(Response.Success(1)); }, TestContext.Current.CancellationToken));
        calls.Should().Be(0);
    }

    /// <summary>Selected composite stops or collects, in registration order, and maps exactly once.</summary>
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public async Task SelectedCompositePreservesOrdering(bool collect, int expected)
    {
        var calls = new List<string>();
        var maps = 0;
        var handlers = 0;
        ContractValidator<Request>[] validators = [new NamedRules("A", calls.Add), new NamedRules("B", calls.Add)];
        var composite = CompositeContractValidator<Request>.CreateSelected(validators, collect);
        validators[0] = new NamedRules("C", calls.Add);
        using var provider = Services(composite, new Selector((_, _) => new(ContractValidationSelection<Request>.Create(["Edit"]))), () => maps++)
            .BuildServiceProvider();
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        var result = await behavior.Handle(new Request("", 0), (_, _) => { handlers++; return new(Response.Success(1)); }, TestContext.Current.CancellationToken);
        Codes(result).Should().Equal(new[] { "A", "B" }.Take(expected));
        calls.Should().Equal(new[] { "A", "B" }.Take(expected));
        maps.Should().Be(1);
        handlers.Should().Be(0);
    }

    /// <summary>Nonempty explicit selection also supports a synchronous-only fluent registration.</summary>
    [Fact]
    public async Task SyncRegistrationUsesSelectedFluentRules()
    {
        var services = new ServiceCollection()
            .AddContractTypedResultValidation<Request, int>((IContractValidator<Request>)new Rules())
            .AddSingleton<IContractValidationSelector<Request, Response>>(
                new Selector((_, _) => new(ContractValidationSelection<Request>.Create(["Edit"]))));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        Codes(await behavior.Handle(new Request("", 0), Next, TestContext.Current.CancellationToken)).Should().Equal("EDIT.NAME");
    }

    /// <summary>Cancellation before or after selection stops validation and the mapper.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationAtSelectorBoundaryStopsPipeline(bool before)
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var selectors = 0;
        var calls = new List<string>();
        var maps = 0;
        var handlers = 0;
        var selector = new Selector((_, token) =>
        {
            selectors++;
            token.Should().Be(source.Token);
            source.Cancel();
            return new(ContractValidationSelection<Request>.Create(["Edit"]));
        });
        using var provider = Services(new NamedRules("A", calls.Add), selector, () => maps++).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        if (before)
            source.Cancel();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await behavior.Handle(new Request("", 0), (_, _) => { handlers++; return new(Response.Success(1)); }, source.Token));
        error.CancellationToken.Should().Be(source.Token);
        selectors.Should().Be(before ? 0 : 1);
        calls.Should().BeEmpty();
        maps.Should().Be(0);
        handlers.Should().Be(0);
    }

    /// <summary>Cancellation from the first validator prevents admission of the next.</summary>
    [Fact]
    public async Task SelectedCompositeChecksTokenBetweenValidators()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var calls = new List<string>();
        var composite = CompositeContractValidator<Request>.CreateSelected(
            [new NamedRules("A", name => { calls.Add(name); source.Cancel(); }), new NamedRules("B", calls.Add)], true);
        using var provider = Services(composite, new Selector((_, _) => new(ContractValidationSelection<Request>.Create(["Edit"]))),
            () => throw new InvalidOperationException("Mapper must not run.")).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await behavior.Handle(new Request("", 0), Next, source.Token));
        calls.Should().Equal("A");
    }

    /// <summary>Selector failures are propagated without calling validator, mapper or handler.</summary>
    [Fact]
    public async Task SelectorExceptionIsNotMapped()
    {
        var failure = new InvalidOperationException("Selector failure");
        var calls = new List<string>();
        using var provider = Services(new NamedRules("A", calls.Add), new Selector((_, _) => throw failure),
            () => throw new InvalidOperationException("Mapper must not run.")).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Response>(scope.ServiceProvider);
        (await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await behavior.Handle(new Request("", 0), Next, TestContext.Current.CancellationToken))).Should().BeSameAs(failure);
        calls.Should().BeEmpty();
    }

    /// <summary>Invalid configuration rejects null contexts/lists and blank RuleSets explicitly.</summary>
    [Fact]
    public void SelectionConfigurationRejectsInvalidInputs()
    {
        Assert.Throws<ArgumentException>(() => ContractValidationSelection<Request>.Create([" "]));
        Assert.Throws<ArgumentNullException>(() => ContractValidationSelection<Request>.CreateWithContext<decimal>(null!));
        Assert.Throws<ArgumentNullException>(() => CompositeContractValidator<Request>.CreateSelected(null!));
        Assert.Throws<ArgumentNullException>(() => CompositeContractValidator<Request>.CreateSelected([null!]));
    }

    private static IServiceCollection Services(IContractAsyncValidator<Request> validator, Selector? selector, Action? mapped = null)
    {
        var services = new ServiceCollection().AddContractValidation<Request, Response>(validator, errors =>
        {
            mapped?.Invoke();
            return Response.Failure(errors);
        });
        if (selector is not null)
            services.AddScoped<IContractValidationSelector<Request, Response>>(_ => selector);
        return services;
    }

    private static ValueTask<Response> Next(Request request, CancellationToken token) => new(Response.Success(1));

    private static IEnumerable<string> Codes(Response response)
    {
        response.TryGetError(out var errors).Should().BeTrue();
        return errors!.Issues.Select(issue => issue.Code!);
    }

    private sealed record Request(string Name, decimal Amount) : IRequest<Response>;

    private sealed class Selector(Func<Request, CancellationToken, ValueTask<ContractValidationSelection<Request>?>> select)
        : IContractValidationSelector<Request, Response>
    {
        public ValueTask<ContractValidationSelection<Request>?> SelectAsync(Request request, CancellationToken cancellationToken)
            => select(request, cancellationToken);
    }

    private sealed class ScopeOptions
    {
        public ContractValidationContext<decimal>? Context { get; set; }
    }

    private sealed class Rules : ContractValidator<Request>
    {
        public Rules()
        {
            RuleFor(request => request.Name).NotEmpty().WithErrorCode("DEFAULT.NAME");
            RuleSet("Create", () =>
            {
                RuleFor(request => request.Name).NotEmpty().WithErrorCode("CREATE.NAME");
                RuleFor(request => request.Amount).GreaterThan(0).WithErrorCode("CREATE.AMOUNT");
            });
            RuleSet("Edit", () => RuleFor(request => request.Name).NotEmpty().WithErrorCode("EDIT.NAME"));
        }
    }

    private sealed class ContextRules : ContractValidator<Request>
    {
        public ContextRules(Func<Request, decimal, ContractValidationContext<decimal>, CancellationToken, ValueTask<bool>> predicate)
            => RuleSet("Edit", () => RuleFor(request => request.Amount)
                .MustAsyncWithContext(predicate).WithMessage("{PropertyValue}").WithErrorCode("EDIT.AMOUNT"));
    }

    private sealed class NamedRules : ContractValidator<Request>
    {
        public NamedRules(string code, Action<string> called)
            => RuleSet("Edit", () => RuleFor(request => request.Amount).Must(_ =>
            {
                called(code);
                return false;
            }).WithErrorCode(code));
    }

    private sealed class LegacyAsync(Action called) : IContractAsyncValidator<Request>
    {
        public ValueTask<Result<Request, ValidationErrors>> ValidateAsync(Request instance, CancellationToken cancellationToken)
        {
            called();
            return new(Result<Request, ValidationErrors>.Success(instance));
        }
    }
}
