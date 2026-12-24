---
name: resultus-contracts-mediator
description: "Trigger: ResulTus.Contracts.Mediator, ContractValidationBehavior, AddContractValidation, AddContractTypedResultValidation. Validate requests in Mediator."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when a Mediator request should be validated by a `ResulTus.Contracts` validator before its handler runs, or when validation failures must map to an application error type.

## Hard Rules

- `ContractValidationBehavior<TRequest, TResponse>` is discovered automatically by the mediator generator and runs outermost at order `-1000`.
- Register validator and failure mapper together using an `AddContractValidation`, `AddContractResultValidation` or `AddContractTypedResultValidation` helper; a validator without a mapper fails at mediator construction with `InvalidOperationException`.
- Requests without a registered validator pass through unchanged.
- Async validators are awaited with the pipeline cancellation token; invalid requests short-circuit without calling `next`.
- Keep application errors such as `RequestError` in the consuming application and use the generic typed-result bridge `AddContractTypedResultValidation<TRequest, TSuccess, TError>(validator, errorFactory)` instead of adding a dependency to core packages.
- Instance overloads accept `IContractValidator<T>` and `IContractAsyncValidator<T>`; type overloads accept a validator class resolved by DI for injected rules or fluent validators with dependencies.

## Decision Gates

| Response shape | Helper |
| --- | --- |
| `Result<TSuccess>` | `AddContractResultValidation<TRequest, TSuccess>(validator, errorCode = "Validation.Failed")` |
| `Result<TSuccess, ValidationErrors>` | `AddContractTypedResultValidation<TRequest, TSuccess>(validator)` |
| `Result<TSuccess, TError>` with app error | `AddContractTypedResultValidation<TRequest, TSuccess, TError>(validator, errors => new AppError(...))` |
| Arbitrary response object | `AddContractValidation<TRequest, TResponse>(validator, failureFactory)` |
| Validator needs container dependencies | Overloads taking `TValidator` with the same failure/error factory |

## Execution Steps

1. Reference `ResulTus.Contracts`, `ResulTus.Mediator` and `ResulTus.Contracts.Mediator` together with their source generators.
2. Register the validator and mapper in DI using the helper matching the response shape.
3. Ensure the validator type implements `IContractValidator<TRequest>` or `IContractAsyncValidator<TRequest>`.
4. Register dependencies before resolving `IMediator`.
5. Trust the behavior to validate before default-order `0` behaviors; add a lower-order behavior only to run before validation.

## Output Contract

Return the DI registration plus the behavior expectation: which requests short-circuit, which mapper creates the failure, and whether validation is synchronous or awaited.

## References

No additional local files; this skill is self-contained.
