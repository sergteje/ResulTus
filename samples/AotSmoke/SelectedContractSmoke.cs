// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Contracts;
using ResulTus.Contracts.Mediator;
using ResulTus.Mediator;
using ResulTus.Validation;

internal static class SelectedContractSmoke
{
    internal static async Task RunAsync()
    {
        var validator = CompositeContractValidator<Request>.CreateSelected([new Rules()]);
        var services = new ServiceCollection()
            .AddContractTypedResultValidation<Request, int>(validator)
            .AddScoped<IContractValidationSelector<Request, Result<int, ValidationErrors>>>(_ => new Selector());
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<Request, Result<int, ValidationErrors>>(scope.ServiceProvider);
        var failure = await behavior.Handle(new Request(5), Next, CancellationToken.None);
        if (!failure.TryGetError(out var errors) || errors is null || errors.Issues[0].Code != "AMOUNT")
            throw new InvalidOperationException("Native selected contract failure did not preserve the mapped issue.");
        var success = await behavior.Handle(new Request(1), Next, CancellationToken.None);
        if (!success.TryGetValue(out var value) || value != 1)
            throw new InvalidOperationException("Native selected contract success did not reach the handler.");
    }

    private static ValueTask<Result<int, ValidationErrors>> Next(Request request, CancellationToken token)
        => new(Result<int, ValidationErrors>.Success(request.Amount));

    private sealed record Request(int Amount) : IRequest<Result<int, ValidationErrors>>;

    private sealed class Rules : ContractValidator<Request>
    {
        public Rules() => RuleSet("Edit", () => RuleFor(request => request.Amount)
            .MustWithContext<int>((_, amount, context) => amount <= context.Data).WithErrorCode("AMOUNT"));
    }

    private sealed class Selector : IContractValidationSelector<Request, Result<int, ValidationErrors>>
    {
        public ValueTask<ContractValidationSelection<Request>?> SelectAsync(Request request, CancellationToken cancellationToken)
            => new(ContractValidationSelection<Request>.CreateWithContext(
                new ContractValidationContext<int>(2), ["Edit"], ["Amount"]));
    }
}
