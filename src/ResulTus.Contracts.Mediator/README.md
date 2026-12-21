# ResulTus.Contracts.Mediator — contract validation in the mediator pipeline

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Contracts.Mediator?label=nuget)](https://www.nuget.org/packages/ResulTus.Contracts.Mediator)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Contracts.Mediator?label=downloads)](https://www.nuget.org/packages/ResulTus.Contracts.Mediator)

Optional bridge between [`ResulTus.Contracts`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Contracts/README.md)
and [`ResulTus.Mediator`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mediator/README.md).
It ships an open generic `ContractValidationBehavior<TRequest, TResponse>` that the mediator source
generator discovers automatically and runs outermost (order `-1000`): when a request has a
registered `IContractValidator<TRequest>`, validation runs before the handler and an invalid
request short-circuits with the mapped failure response.

`ResulTus.Contracts` stays independent of Mediator; only consumers that reference this package pay
for the integration.

## Install

```bash
dotnet add package ResulTus.Contracts
dotnet add package ResulTus.Contracts.SourceGenerators
dotnet add package ResulTus.Contracts.Mediator
dotnet add package ResulTus.Mediator
dotnet add package ResulTus.Mediator.SourceGenerators
```

## Dependencies

- [`ResulTus.Contracts`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Contracts/README.md)
  — attributes, `IContractValidator<T>` and generated validators.
- [`ResulTus.Mediator`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mediator/README.md)
  — `IPipelineBehavior<TRequest, TResponse>` and the request/handler contracts.
- `Microsoft.Extensions.DependencyInjection.Abstractions` — the registration helpers.

## Usage

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Contracts;
using ResulTus.Contracts.Mediator;
using ResulTus.Mediator;

[Contract]
public sealed class ContractMediatorForm : IRequest<Result<string>>
{
    [ContractRequired]
    public string? Name { get; set; }
}

public sealed class ContractMediatorFormHandler : IRequestHandler<ContractMediatorForm, Result<string>>
{
    public ValueTask<Result<string>> Handle(ContractMediatorForm request, CancellationToken cancellationToken)
        => new(Result<string>.Success("hello " + request.Name));
}

public static class ContractMediatorComposition
{
    public static IServiceCollection AddContractMediator(this IServiceCollection services)
        => services
            .AddContractResultValidation<ContractMediatorForm, string>(ContractMediatorFormValidator.Instance)
            .AddResulTusMediator();
}
```

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus.Mediator;

var contractServices = new ServiceCollection();
contractServices.AddContractMediator();
using var contractProvider = contractServices.BuildServiceProvider();
using var contractScope = contractProvider.CreateScope();
var contractMediator = contractScope.ServiceProvider.GetRequiredService<IMediator>();
var contractResult = await contractMediator.Send(new ContractMediatorForm { Name = "Ann" });
```

## Registration helpers

| Helper | Response shape | Failure mapping |
| --- | --- | --- |
| `AddContractValidation<TRequest, TResponse>(validator, failureFactory)` | any `TResponse` | calls `failureFactory(ValidationErrors)`. |
| `AddContractResultValidation<TRequest, TSuccess>(validator, errorCode = "Validation.Failed")` | `Result<TSuccess>` | `Failure(errors.ToError(errorCode))`. |
| `AddContractTypedResultValidation<TRequest, TSuccess>(validator)` | `Result<TSuccess, ValidationErrors>` | `Failure(errors)`, preserving every issue. |

Each helper registers `IContractValidator<TRequest>` (the generated validator singleton) and an
`IContractValidationFailureMapper<TRequest, TResponse>`.

## Behaviour

- Requests without a registered validator pass through to the next behavior or handler unchanged.
- Requests with a validator run it once; a valid request calls `next`, an invalid request returns the
  mapped failure without calling `next`.
- A registered validator without a registered mapper fails at mediator construction with a clear
  `InvalidOperationException` naming the request and response types.
- Order `-1000` runs validation before behaviors with the default order `0`; add a behavior with a
  lower order if something must run before validation.
- No reflection runs at runtime; the behavior resolves the closed validator and mapper through DI.

## Related packages

- [`ResulTus.Contracts`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Contracts/README.md)
  — the attributes and generated validators.
- [`ResulTus.Mediator`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mediator/README.md)
  — the mediator dispatcher and pipeline.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Contracts guide](https://github.com/sergteje/ResulTus/blob/main/docs/contracts.md) — rules,
  composition, diagnostics and Mediator integration.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
