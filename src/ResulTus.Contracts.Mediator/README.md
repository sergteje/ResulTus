# ResulTus.Contracts.Mediator — contract validation in the mediator pipeline

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Contracts.Mediator?label=nuget)](https://www.nuget.org/packages/ResulTus.Contracts.Mediator)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Contracts.Mediator?label=downloads)](https://www.nuget.org/packages/ResulTus.Contracts.Mediator)

Optional bridge between [`ResulTus.Contracts`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Contracts/README.md)
and [`ResulTus.Mediator`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mediator/README.md).
It ships an open generic `ContractValidationBehavior<TRequest, TResponse>` that the mediator source
generator discovers automatically and runs outermost (order `-1000`): when a request has a
registered `IContractValidator<TRequest>` or `IContractAsyncValidator<TRequest>`, validation runs
before the handler and an invalid request short-circuits with the mapped failure response. An
asynchronous validator is awaited with the pipeline cancellation token and takes precedence.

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
| `AddContractTypedResultValidation<TRequest, TSuccess, TError>(validator, errorFactory)` | `Result<TSuccess, TError>` | `Failure(errorFactory(errors))`, so application errors such as a request error need no per-request mapper. |
| `AddContractValidation<TRequest, TResponse, TValidator>(failureFactory)` | any `TResponse` | Resolves the generated validator type through DI (for `Inject = true` rules) and maps with `failureFactory`. |
| `AddContractTypedResultValidation<TRequest, TSuccess, TError, TValidator>(errorFactory)` | `Result<TSuccess, TError>` | Same DI-constructed validator type with `Failure(errorFactory(errors))`. |

Each helper registers the validator (instance or DI-constructed type) as `IContractValidator<TRequest>`
or `IContractAsyncValidator<TRequest>` and an `IContractValidationFailureMapper<TRequest, TResponse>`.
The generic `errorFactory` overloads are the bridge for application-owned errors: keep
`RequestError` and any `CommonErrors` factory in the application and pass a factory such as
`errors => new RequestError(CommonErrors.ValidationError(), errors)`.

## Ordered validator composition

`CompositeContractValidator<T>` takes an ordered snapshot of validation delegates and implements the asynchronous validator interface. Each delegate can call a synchronous or asynchronous validator. All delegates receive the original request, and the composite returns that original request on success; a validator's replacement success value is not passed to later validators. Enable `collectAll` to aggregate issues in order, or leave it disabled to stop at the first failure. Construct and register the composite inside the request scope when validators use scoped dependencies. Register the existing request/response failure mapper separately so applications can retain their own error types and logging policy.

## Request-scoped validation selection

Register an optional `IContractValidationSelector<TRequest, TResponse>` in the same service scope as the mediator.
Its asynchronous `SelectAsync(request, cancellationToken)` returns a `ContractValidationSelection<TRequest>` or
`null` to explicitly use the validator's ordinary behavior.

Create selections with `ContractValidationSelection<TRequest>.Create(ruleSets, propertyPaths)` or
`CreateWithContext(context, ruleSets, propertyPaths)`, using a typed `ContractValidationContext<TData>`.
Rule set names and property paths are snapshotted. Null/empty rule sets mean the ordinary default chains;
null paths select all paths in those chains. The Contracts API owns path resolution and validation semantics; an unknown nonblank RuleSet selects no matching chains, and malformed or unresolved paths are structured validation failures. Select only application-defined RuleSets.
Explicit culture is per execution; it never changes ambient culture. Context data must be immutable or safe
for concurrent calls.

Non-null selections require the winning registered validator to be a fluent `ContractValidator<TRequest>`
or a composite constructed with `CompositeContractValidator<TRequest>.CreateSelected(validators, collectAll)`.
Register scoped selectors and scoped validators/composites with the normal DI helpers or explicit scoped
registrations as appropriate. Every selected composite member receives the original request and the same
selection; when paths are selected, each member must support those paths. Existing delegate composites
and legacy/generated validators are intentionally not selected implicitly: a non-null selection for an
unsupported winner is a configuration error. Registering only a selector never creates a validator or prevents
the no-validator bypass. Async validator precedence is unchanged.

Selectors and validation execute sequentially, with caller cancellation observed before/after selection and
selected validation. Unexpected exceptions, including cancellation, propagate unchanged. The ordinary Result
failure mapper runs once and the handler is not called after failure. This API does not introduce an advisory
report or classify warnings as success: ordinary validation failures stay failures.

## Behaviour

- Requests without a registered validator pass through to the next behavior or handler unchanged.
- Requests with a validator run it once (an `IContractAsyncValidator<TRequest>` is awaited with the
  cancellation token); a valid request calls `next`, an invalid request returns the mapped failure
  without calling `next`.
- Registration overloads accepting a validator instance are available for both
  `IContractValidator<TRequest>` and `IContractAsyncValidator<TRequest>`.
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

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
