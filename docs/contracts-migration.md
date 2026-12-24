# Migrating Arquitectura from FluentValidation to ResulTus.Contracts

This guide is the 1.0.0 migration plan for the `Contracts` validation contract. It covers the
separate Arquitectura repository in the order Weather → Auth → DataTable; executing the consumer
changes and removing FluentValidation are follow-up work in that repository after the ResulTus
packages are published.

## 1. Prepare

1. Add `ResulTus.Contracts` and, only if validation runs through Mediator, `ResulTus.Contracts.Mediator`
   to the packages that own validators. Keep `ResulTus.Validation.FluentValidation` out of new
   references.
2. Replace each production `AbstractValidator<T>` with a `ContractValidator<T>` (or use a generated
   `[Contract]` validator where declarative attributes fit).
3. Replace `RuleFor(x => x.Prop)` lambdas with the same syntax; the getter is a `Func` and the path
   comes from `[CallerArgumentExpression]`. For computed selectors pass `propertyName:` or use
   `.OverridePropertyName(...)`.
4. Translate `WithMessage`, `WithErrorCode`, `When`, `Unless`, `Cascade`, `Must`, `MustAsync`,
   `RuleForEach`, `ChildRules`, `SetValidator`, `Custom` and `CustomAsync` using the
   [migration map](contracts.md#migration-map-from-fluentvalidation).
5. Register fluent validators explicitly with the `ResulTus.Contracts.Mediator` overload that takes a
   validator type, or construct them directly. Do not scan assemblies.

## 2. Golden comparison before each module

For one representative invalid request per validator, capture field paths, messages, codes and issue
order from the FluentValidation result and from the new `Result<T, ValidationErrors>` result. Record
any intentional difference (for example new default codes) in the feature log for that module.

| Module | Validators to migrate | Main concerns to check |
| --- | --- | --- |
| Weather | 3 | Cross-property `When`, `Must`, nested DTO rules and exact error messages. |
| Auth | 3 | String length/email rules, conditional rules, async uniqueness checks if any. |
| DataTable | 15 | Collection `RuleForEach`/`ChildRules`, range comparisons, `InclusiveBetween`, and indexed field paths. |

## 3. Adopt the failure bridge

Keep `RequestError` in Arquitectura. Map validation failures in consumer code through the generic
typed-result bridge:

```text
services.AddContractTypedResultValidation<SomeRequest, SomeResponse, RequestError, SomeRequestValidator>(
    errors => new RequestError(CommonErrors.ValidationError(), errors));
```

`ResulTus.Contracts` does not reference `RequestError` or `CommonErrors`.

## 4. Remove FluentValidation

After all module slices pass their golden comparisons:

- Remove `FluentValidation`, `FluentValidation.DependencyInjectionExtensions` and
  `ResulTus.Validation.FluentValidation` references from every project and from
  `Directory.Packages.props`.
- Replace `AddValidatorsFromAssembly` with explicit registration or generated validators.
- Replace `ValidationBehavior` with a behavior calling `IContractValidator<TRequest>` /
  `IContractAsyncValidator<TRequest>` (or `ResulTus.Contracts.Mediator`) and preserve rejection
  logging of the request name and invalid fields.
- Replace `TestValidate` / `ShouldHaveValidationErrorFor` test usages with `ResulTus.Testing`
  `TestValidate` / `ShouldHaveValidationErrorFor` and remove `using FluentValidation`.
- Add a dependency-graph check that fails if any FluentValidation package or namespace is
  reintroduced.

The ResulTus 1.0.0 slice ships this plan and the documented migration map; the Arquitectura
migration itself is the consumer follow-up tracked by CV-70 to CV-75.
