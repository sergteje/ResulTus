// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Contracts;
using ResulTus.Contracts.Mediator;
using ResulTus.Mediator;
using ResulTus.Validation;
using System.Globalization;

internal static class SelectedBehaviorProbe
{
    internal static async Task RunAsync()
    {
        var services = new ServiceCollection()
            .AddContractTypedResultValidation<SelectedRequest, string>((IContractAsyncValidator<SelectedRequest>)new SelectedValidator())
            .AddResulTusMediator();
        services.AddScoped<SelectionOptions>(_ => new());
        services.AddScoped<IContractValidationSelector<SelectedRequest, Result<string, ValidationErrors>>>(provider =>
            new SelectedSelector(provider.GetRequiredService<SelectionOptions>()));
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var esScope = provider.CreateScope();
        using var enScope = provider.CreateScope();
        esScope.ServiceProvider.GetRequiredService<SelectionOptions>().Context = new(10m, new CultureInfo("es-ES"));
        enScope.ServiceProvider.GetRequiredService<SelectionOptions>().Context = new(15m, new CultureInfo("en-US"));
        var es = esScope.ServiceProvider.GetRequiredService<IMediator>();
        var en = enScope.ServiceProvider.GetRequiredService<IMediator>();
        var esRequest = es.Send(new SelectedRequest("Edit", "", 12.5m)).AsTask();
        var enRequest = en.Send(new SelectedRequest("Edit", "", 12.5m)).AsTask();
        var invalid = await esRequest;
        if (!invalid.TryGetError(out var errors) || errors is null || errors.Issues.Count != 1
            || errors.Issues[0] != new ValidationIssue("Amount", "12,5", "EDIT.AMOUNT"))
            throw new InvalidOperationException("Selected validation must preserve explicit culture, field and code.");
        var valid = await enRequest;
        if (!valid.IsSuccess)
            throw new InvalidOperationException("Selected validation must use request scope context.");
        var create = await en.Send(new SelectedRequest("Create", "", 1));
        if (!create.TryGetError(out var createErrors) || createErrors is null
            || createErrors.Issues[0].Code != "CREATE.NAME")
            throw new InvalidOperationException("Selected validation must select create rules.");
    }

    private sealed class SelectionOptions
    {
        public ContractValidationContext<decimal>? Context { get; set; }
    }

    private sealed class SelectedSelector(SelectionOptions options)
        : IContractValidationSelector<SelectedRequest, Result<string, ValidationErrors>>
    {
        public ValueTask<ContractValidationSelection<SelectedRequest>?> SelectAsync(SelectedRequest request, CancellationToken token)
            => new(request.Mode == "Create"
                ? ContractValidationSelection<SelectedRequest>.Create(["Create"])
                : ContractValidationSelection<SelectedRequest>.CreateWithContext(options.Context!, ["Edit"], ["Amount"]));
    }

    private sealed class SelectedValidator : ContractValidator<SelectedRequest>
    {
        public SelectedValidator()
        {
            RuleSet("Create", () => RuleFor(request => request.Name).NotEmpty().WithErrorCode("CREATE.NAME"));
            RuleSet("Edit", () => RuleFor(request => request.Amount)
                .MustWithContext<decimal>((_, amount, context) => amount <= context.Data)
                .WithMessage("{PropertyValue}").WithErrorCode("EDIT.AMOUNT"));
        }
    }
}

public sealed record SelectedRequest(string Mode, string Name, decimal Amount) : IRequest<Result<string, ValidationErrors>>;

public sealed class SelectedRequestHandler : IRequestHandler<SelectedRequest, Result<string, ValidationErrors>>
{
    public ValueTask<Result<string, ValidationErrors>> Handle(SelectedRequest request, CancellationToken cancellationToken)
        => new(Result<string, ValidationErrors>.Success(request.Name));
}
