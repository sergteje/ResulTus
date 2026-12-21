# Contracts

`ResulTus.Contracts` provides declarative validation whose implementation is generated at compile
time. A top-level class, record or struct marked with `[Contract]` gets a same-namespace
`<Type>Validator` implementing `IContractValidator<T>`; validation returns
`Result<T, ValidationErrors>` and runs without reflection.

## Install

```bash
dotnet add package ResulTus.Contracts
dotnet add package ResulTus.Contracts.SourceGenerators
```

`ResulTus.Contracts` carries the attributes and validator interfaces and references
`ResulTus.Validation` for `ValidationErrors`/`ValidationIssue` and `ResulTus` for `Result`.
`ResulTus.Contracts.SourceGenerators` is the incremental generator that emits the validators.

## Boundary with the other validation packages

- `ResulTus.Validation` validates DataAnnotations attributes by reflection and returns the same
  `ValidationErrors`; it carries `[RequiresUnreferencedCode]`.
- `ResulTus.Validation.FluentValidation` runs a FluentValidation `IValidator<T>` and projects its
  result onto the same `ValidationErrors`.
- `ResulTus.Contracts` is the compile-time generated route: declarations drive generated code with
  no reflection and no runtime rule discovery. It does not duplicate DataAnnotations or
  FluentValidation, and keeps validation independent of Mediator; any handler can call a generated
  validator directly.

## Declaring a contract

```csharp
using ResulTus.Contracts;

[Contract]
public sealed class ContractSignUpForm
{
    [ContractRequired]
    [ContractMinLength(3)]
    [ContractMaxLength(40)]
    public string? Name { get; set; }

    [ContractRange(18, 120)]
    public int Age { get; set; }

    [ContractRequired]
    public string? Email { get; set; }
}
```

```csharp
using ResulTus;
using ResulTus.Validation;

var result = ContractSignUpFormValidator.Instance.Validate(
    new ContractSignUpForm { Name = "Ann", Age = 30, Email = "ann@example.test" });
```

`Instance` is a public static readonly singleton. `Validate` throws `ArgumentNullException` for a
null reference contract, evaluates the declared public or internal properties in ordinal name
order, and collects every violation:

```csharp
using ResulTus.Validation;

var invalid = ContractSignUpFormValidator.Instance.Validate(
    new ContractSignUpForm { Name = "A", Age = 12, Email = null });
if (invalid.TryGetError(out var errors) && errors is not null)
{
    foreach (ValidationIssue issue in errors.Issues)
    {
        System.Console.WriteLine($"{issue.Field} | {issue.Code} | {issue.Message}");
    }
}
```

Default codes are `Contract.Required`, `Contract.MinLength`, `Contract.MaxLength`,
`Contract.Range`, `Contract.Compare` and `Contract.Rule`. Every attribute accepts `Message` and
`Code` to override the default message and code. Validation rules:

| Attribute | Applies to | Behaviour |
| --- | --- | --- |
| `[ContractRequired]` | reference, nullable, string, collection | null fails; strings also reject empty/whitespace; collections are only checked for null. |
| `[ContractMinLength(n)]` / `[ContractMaxLength(n)]` | string, array, countable collection | `Length` for strings/arrays, `Count` for collections; skipped when the value is null. |
| `[ContractRange(min, max)]` | numeric (`sbyte`..`ulong`, `float`, `double`, `decimal`, nullable) | inclusive bounds; nullable values are checked only when present. |
| `[ContractCompare(other, comparison)]` | property vs another property | `Equal`/`NotEqual` use `EqualityComparer<T>.Default`; ordering uses `Comparer<T>.Default.Compare`. |
| `[ContractRule(typeof(Rule))]` | any property | instantiates the rule once and calls `IContractRule<T>.TryValidate`. |

## Cross-property comparisons

```csharp
using ResulTus.Contracts;

[Contract]
public sealed class ContractWindow
{
    [ContractCompare(nameof(End), ContractComparison.LessThan)]
    public int Start { get; set; }

    [ContractCompare(nameof(Start), ContractComparison.GreaterThanOrEqual)]
    public int End { get; set; }
}
```

The comparison enum has `Equal`, `NotEqual`, `LessThan`, `LessThanOrEqual`, `GreaterThan` and
`GreaterThanOrEqual`. Ordering comparisons require an `IComparable` property type; equality works
for any type.

## Custom rules

```csharp
using ResulTus.Contracts;

public sealed class ContractEvenRule : IContractRule<int>
{
    public bool TryValidate(int value, out string? errorMessage)
    {
        if (value % 2 != 0)
        {
            errorMessage = "The value must be even.";
            return false;
        }

        errorMessage = null;
        return true;
    }
}
```

```csharp
using ResulTus.Contracts;

[Contract]
public sealed class ContractLevelForm
{
    [ContractRule(typeof(ContractEvenRule), Code = "EVEN_REQUIRED")]
    public int Level { get; set; }
}
```

The rule type is instantiated once in a static field of the validator. A null message returned by
the rule falls back to the attribute `Message` or `"The value is invalid."`; `Code` defaults to
`Contract.Rule`.

## Composition and collections

A property whose type is another `[Contract]` is validated automatically; a collection whose
element type is a `[Contract]` validates every non-null element in enumeration order. Nullable
value-struct contracts and non-nullable struct contracts are supported.

```csharp
using System.Collections.Generic;
using ResulTus.Contracts;

[Contract]
public sealed class ContractAddress
{
    [ContractRequired]
    public string? City { get; set; }
}

[Contract]
public sealed class ContractOrderLine
{
    [ContractRequired]
    public string? Sku { get; set; }

    [ContractRange(1, 100)]
    public int Quantity { get; set; }
}

[Contract]
public sealed class ContractOrder
{
    public ContractAddress? Shipping { get; set; }

    public List<ContractOrderLine>? Lines { get; set; }
}
```

Nested issues carry prefixed fields (`Shipping.City`, `Lines[0].Sku`); an object-level nested issue
with an empty field maps to the property prefix itself. Collection length attributes apply to the
collection; null collection elements and null nested values are skipped. Cyclic object graphs are
not detected.

## Diagnostics

| Id | Meaning |
| --- | --- |
| `RESULTCONTRACT001` | `[Contract]` type must be top-level, non-static, non-generic and not file-local. |
| `RESULTCONTRACT002` | Length rule needs a non-negative value on a string, array or countable collection; MinLength <= MaxLength. |
| `RESULTCONTRACT003` | Range rule needs a numeric property, minimum <= maximum and bounds that fit the type. |
| `RESULTCONTRACT004` | Compare rule needs an existing accessible same-type property; ordering needs `IComparable`. |
| `RESULTCONTRACT005` | Rule type must be accessible, non-abstract, non-generic, parameterless and implement `IContractRule<TProperty>`. |
| `RESULTCONTRACT006` | Generated `<Type>Validator` name collides with an existing type. |
| `RESULTCONTRACT007` | Validation attribute on a property that is not public or internal. |

## Limitations and AOT

- Contracts are top-level, non-static, non-generic types; validated properties are public or
  internal, non-static and declared on the contract itself.
- `[ContractRange]` takes `int` bounds; fractional ranges are not supported in 0.1.0.
- Validators allocate the issue list on each call; validation is not a zero-allocation path.
- The generated validators, rule instantiations and nested calls are direct code, so they run under
  trimming and Native AOT without reflection.

## Mediator integration

`ResulTus.Contracts` stays independent of Mediator. The optional
`ResulTus.Contracts.Mediator` package adds an open generic `ContractValidationBehavior<TRequest,
TResponse>` that the mediator source generator discovers automatically and runs outermost (order
`-1000`). When a request has a registered `IContractValidator<TRequest>`, the behavior validates
before the handler and short-circuits invalid requests with the mapped failure response; requests
without a validator pass through unchanged.

```csharp
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Contracts;
using ResulTus.Contracts.Mediator;
using ResulTus.Mediator;

[Contract]
public sealed class ContractMediatorRequest : IRequest<Result<string>>
{
    [ContractRequired]
    public string? Name { get; set; }
}

public sealed class ContractMediatorRequestHandler : IRequestHandler<ContractMediatorRequest, Result<string>>
{
    public ValueTask<Result<string>> Handle(ContractMediatorRequest request, CancellationToken cancellationToken)
        => new(Result<string>.Success("hello " + request.Name));
}

public static class ContractMediatorSetup
{
    public static IServiceCollection AddContractMediator(this IServiceCollection services)
        => services
            .AddContractResultValidation<ContractMediatorRequest, string>(ContractMediatorRequestValidator.Instance)
            .AddResulTusMediator();
}
```

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus.Mediator;

var mediatorServices = new ServiceCollection();
mediatorServices.AddContractMediator();
using var mediatorProvider = mediatorServices.BuildServiceProvider();
using var mediatorScope = mediatorProvider.CreateScope();
var mediator = mediatorScope.ServiceProvider.GetRequiredService<IMediator>();
var dispatch = await mediator.Send(new ContractMediatorRequest { Name = "Ann" });
```

Registration helpers:

| Helper | Response shape | Failure mapping |
| --- | --- | --- |
| `AddContractValidation<TRequest, TResponse>(validator, failureFactory)` | any `TResponse` | calls `failureFactory(ValidationErrors)`. |
| `AddContractResultValidation<TRequest, TSuccess>(validator, errorCode = "Validation.Failed")` | `Result<TSuccess>` | `Failure(errors.ToError(errorCode))`. |
| `AddContractTypedResultValidation<TRequest, TSuccess>(validator)` | `Result<TSuccess, ValidationErrors>` | `Failure(errors)`, preserving every issue. |

A registered validator without a registered mapper fails at mediator construction with a clear
`InvalidOperationException`; with no validator registered the behavior passes through to `next`.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
