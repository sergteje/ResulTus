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
        var validator = CompositeContractValidator<SmokeSelectedContractRequest>.CreateSelected([new Rules()]);
        var services = new ServiceCollection()
            .AddContractTypedResultValidation<SmokeSelectedContractRequest, int>(validator)
            .AddScoped<IContractValidationSelector<SmokeSelectedContractRequest, Result<int, ValidationErrors>>>(_ => new Selector())
            .AddResulTusMediator();
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var failure = await mediator.Send(new SmokeSelectedContractRequest(5));
        if (!failure.TryGetError(out var errors) || errors is null || errors.Issues[0].Code != "AMOUNT")
            throw new InvalidOperationException("Native selected contract failure did not preserve the mapped issue.");
        var success = await mediator.Send(new SmokeSelectedContractRequest(1));
        if (!success.TryGetValue(out var value) || value != 1)
            throw new InvalidOperationException("Native selected contract success did not reach the handler.");
    }

    private sealed class Rules : ContractValidator<SmokeSelectedContractRequest>
    {
        public Rules() => RuleSet("Edit", () => RuleFor(request => request.Amount)
            .MustWithContext<int>((_, amount, context) => amount <= context.Data).WithErrorCode("AMOUNT"));
    }

    private sealed class Selector : IContractValidationSelector<SmokeSelectedContractRequest, Result<int, ValidationErrors>>
    {
        public ValueTask<ContractValidationSelection<SmokeSelectedContractRequest>?> SelectAsync(
            SmokeSelectedContractRequest request, CancellationToken cancellationToken)
            => new(ContractValidationSelection<SmokeSelectedContractRequest>.CreateWithContext(
                new ContractValidationContext<int>(2), ["Edit"], ["Amount"]));
    }
}

/// <summary>A request exercising selected validation in the generated mediator dispatcher.</summary>
/// <param name="Amount">The amount to validate.</param>
public sealed record SmokeSelectedContractRequest(int Amount) : IRequest<Result<int, ValidationErrors>>;

/// <summary>Handles the selected contract smoke request.</summary>
public sealed class SmokeSelectedContractRequestHandler : IRequestHandler<SmokeSelectedContractRequest, Result<int, ValidationErrors>>
{
    /// <inheritdoc />
    public ValueTask<Result<int, ValidationErrors>> Handle(SmokeSelectedContractRequest request, CancellationToken cancellationToken)
        => new(Result<int, ValidationErrors>.Success(request.Amount));
}
