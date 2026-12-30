# contracts-validation Specification

## Purpose

Defines the target validation contract for `ResulTus.Contracts` (with `ResulTus.Contracts.SourceGenerators`
and `ResulTus.Contracts.Mediator`) as the ResulTus-native replacement for FluentValidation: a
fluent validator surface with conditions, custom and async rules, nested validators, collections,
messages and codes, structured `ValidationErrors`, dependency injection, zero runtime reflection,
and first-class Mediator integration.

This is a durable specification. It supersedes the 0.1–0.2 positioning of Contracts as an
attribute-only generator: attribute-generated validators remain supported and become one authoring
mode alongside fluent validators. It is not a source-for-source or binary clone of FluentValidation;
it mirrors the concepts, rule names and chaining style while using ResulTus results and AOT-safe
implementation rules.

**Status:** implemented and published through 1.0.0 on 2026-12-24 (Contracts 1.0.0; current
Contracts family 1.1.0); the Arquitectura consumer migration (CV-70 to CV-75) remains a separate
follow-up documented in `docs/contracts-migration.md`.

## Positioning and compatibility

| ID | Requirement |
|----|-------------|
| CV-1 | `ResulTus.Contracts` MUST be able to replace FluentValidation in a consuming application (the reference consumer is Arquitectura) without requiring `ResulTus.Validation.FluentValidation`. |
| CV-2 | The fluent surface MUST use the familiar names `RuleFor`, `RuleForEach`, `When`, `Unless`, `Must`, `MustAsync`, `ChildRules`, `SetValidator`, `WithMessage`, `WithErrorCode`, `OverridePropertyName`, `CascadeMode`, `NotEmpty`, `NotNull`, `Length`, `MinimumLength`, `MaximumLength`, `EmailAddress`, `Matches`, `GreaterThan`, `GreaterThanOrEqualTo`, `LessThan`, `LessThanOrEqualTo`, `InclusiveBetween`, `ExclusiveBetween`, `Equal`, `NotEqual`, `Custom` and `CustomAsync`. |
| CV-3 | The base validator type MUST be `ContractValidator<T>` in namespace `ResulTus.Contracts`. The name `AbstractValidator<T>` MUST NOT be declared by ResulTus, so a consumer can keep FluentValidation referenced during a phased migration without a type-name collision. |
| CV-4 | A validator written against `ContractValidator<T>` MUST implement both `IContractValidator<T>` and `IContractAsyncValidator<T>` from `ResulTus.Contracts`; existing `IContractValidator<T>`/`IContractAsyncValidator<T>` signatures MUST NOT change. |
| CV-5 | Validation MUST return `Result<T, ValidationErrors>` using `ResulTus.Validation.ValidationIssue` (`Field`, `Message`, `Code`); validation MUST NOT throw `ValidationException` or any exception for an invalid value. Only invalid arguments (for example a `null` reference instance), a predicate/rule throwing, or caller cancellation propagate exceptions. |
| CV-6 | Existing `[Contract]`, `[ContractRule]`, `[ContractRule(..., Inject = true)]`, generated validators and their diagnostics MUST remain supported and behaviorally unchanged by this feature. |
| CV-7 | `ResulTus.Validation.FluentValidation` and `ResulTus.Contracts` MUST remain independent packages; a consumer can use either, or both during migration. |

## Zero-reflection and AOT constraints

| ID | Requirement |
|----|-------------|
| CV-10 | Runtime validation code MUST NOT use `System.Reflection`, `Expression.Compile`, `Activator.CreateInstance`, `MakeGenericType`, assembly scanning or `Type.GetType`. |
| CV-11 | `RuleFor` and `RuleForEach` MUST accept a `Func<T, TProperty>` / `Func<T, IEnumerable<TElement>>` getter and derive the property path from the caller expression text with `[CallerArgumentExpression]`; no `Expression<Func<...>>` runtime parsing or compilation is required. |
| CV-12 | The path parser MUST support `x => x.Property`, nested member chains `x => x.Request.Email` and `RuleForEach` element prefixes. For a computed getter, callers MUST supply `propertyName` at registration (e.g. `RuleFor(x => x.Name.Trim(), propertyName: "Name")`); otherwise unsupported expression text MUST fail at construction with an `ArgumentException` naming the expression. `OverridePropertyName` renames an already registered chain. |
| CV-13 | The resulting `ValidationIssue.Field` MUST be the member chain without the model parameter, using `.` for nested properties and `[index]` for collection elements (`Request.Email`, `Request.Sorting[0].Id`), matching the naming convention already emitted by generated nested contract validation. |
| CV-14 | The AOT smoke project MUST exercise a fluent validator under trimming and Native AOT and fail if the public fluent path requires dynamic code or reflection. |
| CV-15 | Validation must not require dynamic code generation; if the implementation uses generic rule builders internally, types are closed by the consuming assembly at compile time, never by `MakeGenericType` at runtime. |

## Validator construction and entry points

| ID | Requirement |
|----|-------------|
| CV-20 | `ContractValidator<T>` MUST expose protected `RuleFor`, `RuleForEach`, `When(Func<T,bool>, Action)`, `Unless(Func<T,bool>, Action)` and `RuleSet(string, Action)` configuration methods callable from the derived validator constructor. |
| CV-21 | A validator instance MUST be immutable after construction and safe to reuse concurrently. Validation must keep no mutable per-call state on the validator instance. |
| CV-22 | `Validate(T instance)` MUST run all synchronous rules in declaration order and return success with the instance or failure with every collected issue. |
| CV-23 | `ValidateAsync(T instance, CancellationToken cancellationToken)` MUST run every registered rule in declaration order (awaiting async rules and async child validators) and return the same result shape. The cancellation token MUST be forwarded to `MustAsync`/`CustomAsync` and child async validators; `OperationCanceledException` MUST propagate. |
| CV-24 | If a validator registers at least one asynchronous rule, calling the synchronous `Validate` MUST throw `InvalidOperationException` telling the caller to use `ValidateAsync`, so async rules cannot be silently skipped. If no asynchronous rule exists, `ValidateAsync` MUST complete without awaiting anything asynchronous beyond the synchronous work. |
| CV-25 | For a reference-type `T`, a `null` instance MUST throw `ArgumentNullException`; value-type `T` does not require a null check. |
| CV-26 | The default `RuleLevelCascadeMode` is `CascadeMode.Continue` (run all rules and collect all failures). `CascadeMode.Stop` stops remaining rules in the same `RuleFor` chain after the first failure; validator-level `ClassLevelCascadeMode` controls whether one property's failure stops validating subsequent properties. |
| CV-27 | Issue order MUST be deterministic: rules in declaration order, nested validator issues appended at the position of the parent rule, collection elements in ascending index order. |

## Rules and semantics

| ID | Requirement |
|----|-------------|
| CV-30 | `NotEmpty`: rejects `null`, empty/whitespace strings, empty collections/arrays, `null` nullable value types, and other value types equal to `default(T)` (including `Guid.Empty`). `NotNull`: rejects `null` only (reference types and nullable value types); non-nullable value types always pass. |
| CV-31 | Length rules `Length(min,max)`, `MinimumLength(min)`, `MaximumLength(max)` apply to strings, arrays and countable collections; null values are skipped unless combined with `NotNull`/`NotEmpty`; invalid bounds (negative or `min > max`) MUST throw `ArgumentOutOfRangeException` at validator construction. |
| CV-32 | Comparisons `GreaterThan`, `GreaterThanOrEqualTo`, `LessThan`, `LessThanOrEqualTo` compare `IComparable` values; `InclusiveBetween(from,to)` and `ExclusiveBetween(from,to)` enforce inclusive/exclusive bounds; `Equal` and `NotEqual` use `EqualityComparer<T>.Default`; null values are skipped unless combined with a null rule. Invalid bound ordering MUST throw at construction. |
| CV-33 | `EmailAddress` rejects strings that are not an email address (non-empty, single `@`, non-empty local and domain parts, no whitespace); `Matches(string pattern)` requires a full-string match by default and exposes the pattern in the failure message; regex construction errors propagate at construction time. |
| CV-34 | `Must(Func<TProperty,bool>)` and `Must(Func<T,TProperty,bool>)` fail with the configured message and default code when the predicate returns `false`; predicate exceptions propagate unchanged. `MustAsync` has the same shapes with `ValueTask<bool>` and receives the `CancellationToken`. |
| CV-35 | `Custom` / `CustomAsync` provide a rule context that can add one or more failures with explicit field path (defaulting to the rule property), message and code; custom failures participate in cascade/order like built-in failures. |
| CV-36 | Default rule error codes MUST be `Contract.<RuleName>` (for example `Contract.NotEmpty`, `Contract.MaximumLength`, `Contract.EmailAddress`, `Contract.Must`, `Contract.Custom`) and MUST be overridable with `WithErrorCode`. Default messages are English, documented through XML docs, and use the placeholders defined in CV-41. |
| CV-37 | Nullable value-type and nullable-reference properties MUST validate only when present for value rules (`MinimumLength`, comparisons, `EmailAddress`, `Matches`, `Must`) unless a null rule is also declared in the same chain. |
| CV-38 | Collection rules added to a `RuleForEach` chain (`NotEmpty`, `NotNull`, `MinimumLength`, `MaximumLength`, `Must` over the collection) inspect the collection itself, while `ChildRules` and element rules inspect each element; null elements are handled by the element rules or the collection `Must` predicate explicitly. |

## Modifiers, conditions and messages

| ID | Requirement |
|----|-------------|
| CV-40 | `WithMessage(string)`, `WithMessage(Func<T,string>)` and `WithMessage(Func<T,TProperty,string>)` override the failure message for the rule they follow; `WithErrorCode(string)` overrides its code; `OverridePropertyName(string)` replaces the issue field for that chain. Calling a modifier after a rule affects only that rule chain. |
| CV-41 | Message templates MUST support `{PropertyName}`, `{PropertyValue}`, `{MinLength}`, `{MaxLength}`, `{TotalLength}`, `{ComparisonValue}`, `{From}`, `{To}`, `{ExpectedValue}` and positional `{0}`, `{1}`, … format arguments; literal braces use `{{` and `}}`. Unknown placeholders remain literal or fail deterministically as documented by the test suite. |
| CV-42 | `.When(Func<T,bool>)`, `.When(Func<T,TProperty,bool>)`, `.When((model, value) => ...)` and `.Unless(...)` on a rule chain skip the preceding rule when the condition is false/true respectively; a skipped rule produces no issue and does not affect cascade state. Conditions for groups of rules are covered by CV-43. |
| CV-43 | Validator-level `When(condition, action)` and `Unless(condition, action)` apply the condition to every rule declared inside the action, preserving declaration order and nested condition composition (AND semantics with outer conditions). |
| CV-44 | `Cascade(CascadeMode.Stop)` applies to the chain it follows; when a rule fails, subsequent rules in that chain are not evaluated, while other chains still run unless class-level `CascadeMode.Stop` is configured. |
| CV-45 | A condition predicate that throws propagates unchanged; a condition is evaluated lazily at validation time once per validation call, not at validator construction. |

## Nested validation, collections and child rules

| ID | Requirement |
|----|-------------|
| CV-50 | `SetValidator(IContractValidator<TProperty>)` and `SetValidator(IContractAsyncValidator<TProperty>)` on a property chain run the child validator when the property value is non-null (or for value types when configured), prefixing every child issue's `Field` with the parent path; an empty child field maps to the parent path. |
| CV-51 | `SetValidator` MUST also accept a validator type constructed through a factory or dependency injection; child async validators MUST be awaited by `ValidateAsync` with the same cancellation token. |
| CV-52 | `RuleForEach(x => x.Items).ChildRules(items => { items.RuleFor(i => i.Id).NotEmpty(); })` validates each non-null element in index order, producing fields `Items[0].Id`; nested contracts/child validators inside elements extend the prefix with `Items[0].Child.Name`. `RuleFor(x => x.Child).ChildRules(...)` applies to a nested object property. |
| CV-52a | Collection child rules use `RuleForEach`: `RuleFor` binds `TProperty` to the collection type itself, so C# cannot infer the element type from an untyped `ChildRules` lambda. |
| CV-53 | `RuleForEach` MUST allow mixing collection-level rules and element/child rules in one chain and MUST support nullable collections (a null collection skips element rules unless the chain declares `NotNull`/`NotEmpty`). |
| CV-54 | A child validator that is itself a `ContractValidator<T>` or a generated attribute validator may be composed by `SetValidator`; its issues are flattened into the parent `ValidationErrors` with the parent prefix, preserving child issue order. |
| CV-55 | Attribute-generated nested contract composition and fluent `ChildRules`/`SetValidator` MUST produce the same field-prefix convention (`Parent.Child`, `Items[0].Id`). |

## Testing and diagnostics

| ID | Requirement |
|----|-------------|
| CV-60 | The repository test suite MUST cover every rule, modifier, condition, cascade mode, nested/collection composition, async cancellation, DI validator construction and Mediator short-circuit with public-interface tests. |
| CV-61 | Testing helpers equivalent to FluentValidation.TestHelper (`TestValidate`/assertions such as `ShouldHaveValidationErrorFor` over `ValidationErrors`) MUST be provided for consumers; the owning package is `ResulTus.Testing`, keeping the 25-package family and avoiding a new package solely for assertions. |
| CV-62 | Fluent validators MUST expose XML documentation for every public type and member and include an API snapshot; breaking surface changes follow `odd/specs/versioning.md`. |
| CV-63 | The `ResulTus.Contracts` package validation baseline and changelog MUST be bumped with each delivery slice in `odd/specs/versioning.md`. |

## Delivery slices

| Version | Scope and exit criteria |
|---------|------------------------|
| **0.3.0 — fluent core** | `ContractValidator<T>`, rule builders, `RuleFor`, synchronous `Validate`/`ValidateAsync`, `CascadeMode` core (`Continue`/`Stop` per chain), rules `NotEmpty`, `NotNull`, `Length`/`MinimumLength`/`MaximumLength`, `EmailAddress`, `Matches`, comparisons/`Equal`/`NotEqual`, `Must`/`MustAsync`, modifiers `WithMessage`/`WithErrorCode`/`OverridePropertyName`, condition `When`/`Unless` per rule, DI-constructed validator support through existing registration helpers, API snapshot, docs and tests. Exit: AOT smoke passes; zero reflection; ApiCompat snapshot updated. |
| **0.4.0 — nested, collections and custom** | `RuleForEach`, `ChildRules`, `SetValidator`/child validators (sync and async), collection-level rules, `Custom`/`CustomAsync`, validator-level `When`/`Unless`, cross-property condition expressions, nested/collection path parity with attribute validators, tests for prefix and cancellation propagation. Exit: all rules used by Arquitectura are expressible without FluentValidation. |
| **0.5.0 — parity and testing aids** | Remaining FluentValidation rule catalog (`IsInEnum`, `IsEnumName`, `PrecisionScale`, `Matches` predicate overloads as needed), `RuleSet`, message localization/message-provider hook, testing helpers (CV-61), documentation of default messages/codes and FluentValidation migration map, performance/allocation check of the fluent path. Exit: parity matrix reviewed; no reflection/dynamic code. |
| **1.0.0 — stable validation contract** | API freeze for `ResulTus.Contracts`/`.SourceGenerators`/`.Mediator`, finalized parity matrix against FluentValidation for the supported rule set, stable diagnostics/messages/codes, migration guide for Arquitectura (Weather → Auth → DataTable) and removal plan for `FluentValidation`, `FluentValidation.DependencyInjectionExtensions` and `ResulTus.Validation.FluentValidation` from Arquitectura. |

## Migration exit criteria for Arquitectura

| ID | Requirement |
|----|-------------|
| CV-70 | Every production validator in Arquitectura (3 Auth, 3 Weather, 15 DataTable) MUST be either a `ContractValidator<T>` or a generated `[Contract]` validator, and validation MUST run through `ResulTus.Contracts.Mediator` or an application behavior calling `IContractValidator<T>`/`IContractAsyncValidator<T>`. |
| CV-71 | Arquitectura's `RequestError` mapping MUST use the consumer-side bridge (`errors => new RequestError(CommonErrors.ValidationError(), errors)`); ResulTus.Contracts MUST NOT reference `RequestError` or `CommonErrors`. |
| CV-72 | Golden tests MUST compare field paths, messages, codes and issue order for representative invalid requests before and after each module migration; any intentional difference (for example default code names) MUST be documented in the migration slice. |
| CV-73 | After the final slice, Arquitectura MUST have no `FluentValidation`, `FluentValidation.DependencyInjectionExtensions` or `ResulTus.Validation.FluentValidation` references and no `using FluentValidation`, `AbstractValidator`, `AddValidatorsFromAssembly` or `TestValidate` usages; a dependency-graph/CI check MUST fail if FluentValidation is reintroduced. |
| CV-74 | Validator registration in Arquitectura MUST be explicit or generator-driven; no assembly scanning (`AddValidatorsFromAssembly`) and no runtime reflection-based validator discovery. |
| CV-75 | Validation rejection logging (request name and invalid fields) MUST remain available after replacing `ValidationBehavior`; the mechanism is decided in the Arquitectura migration slice. |

## Non-goals and constraints

- No binary or namespace drop-in for `FluentValidation` types; `ContractValidator<T>` and ResulTus
  names are used, with method names and lambda syntax kept familiar.
- No `Expression<Func<...>>` runtime compilation requirement; callers passing a lambda directly are
  source-compatible, while variables typed as `Expression<Func<...>>` require conversion.
- No assembly scanning, no reflection-based rule discovery, no `ValidationException` flow.
- The 1.0.0 surface is shipped and frozen per `odd/specs/versioning.md`; additive changes follow
  SemVer and breaking changes require a major version.
- FluentValidation parity is limited to the documented rule and behavior matrix; features outside
  that matrix are explicit follow-ups, not implicit promises.

## Scenarios

#### Scenario: Rule path comes from the caller expression without reflection
- GIVEN `RuleFor(x => x.Request.Email).NotEmpty()`
- WHEN an instance with an empty email is validated
- THEN the issue field MUST be `Request.Email` and the default code MUST be `Contract.NotEmpty`

#### Scenario: Async rule receives the cancellation token
- GIVEN `RuleFor(x => x.Name).MustAsync((value, token) => CheckAsync(value, token))`
- WHEN the caller cancels the token passed to `ValidateAsync`
- THEN `ValidateAsync` MUST propagate `OperationCanceledException` and the rule MUST receive that token

#### Scenario: Conditions skip a rule chain
- GIVEN `RuleFor(x => x.PageSize).GreaterThan(0).When(x => x.Page.HasValue)`
- WHEN `Page` is null
- THEN the `PageSize` rule MUST not run and MUST produce no issue

#### Scenario: Nested validation prefixes child fields
- GIVEN `RuleFor(x => x.Request).SetValidator(new RequestShapeValidator())`
- WHEN the child validator reports `Name`
- THEN the parent issue field MUST be `Request.Name`

#### Scenario: Collection child rules produce indexed fields in order
- GIVEN `RuleForEach(x => x.Request.Sorting).ChildRules(item => item.RuleFor(x => x.Id).NotEmpty())`
- WHEN the second element has an empty id
- THEN the issue field MUST be `Request.Sorting[1].Id`

#### Scenario: Cascade Stop stops only the chain
- GIVEN `RuleFor(x => x.Name).NotEmpty().Cascade(CascadeMode.Stop).MaximumLength(10)` and another `RuleFor(x => x.Age).GreaterThan(0)`
- WHEN `Name` is null and `Age` is 0
- THEN the issue list MUST contain the `NotEmpty` failure and the `Age` failure, but no `MaximumLength` failure

#### Scenario: Synchronous Validate rejects an async validator
- GIVEN a validator with `MustAsync`
- WHEN `Validate(instance)` is called
- THEN it MUST throw `InvalidOperationException` directing callers to `ValidateAsync`

#### Scenario: Mediator maps validation failures to an application error
- GIVEN `AddContractTypedResultValidation<TRequest, TSuccess, RequestError, TValidator>(errors => new RequestError(CommonErrors.ValidationError(), errors))`
- WHEN the request fails validation
- THEN the Mediator pipeline MUST short-circuit with that `RequestError` carrying the `ValidationErrors` and MUST not call the handler


## Per-execution context (EVO-302a)

| ID | Requirement |
|----|-------------|
| CV-80 | Direct fluent property predicates MAY opt into a typed `ContractValidationContext<TData>` containing caller data and a read-only culture snapshot. No per-call mutable state may be stored on the configured validator. Caller data must be immutable or concurrency-safe. |
| CV-81 | Contextual entry points preserve legacy rule-set, cascade, order and cancellation semantics; an evaluated context-aware rule must reject missing or mismatched context as API misuse, including for a null property. |
| CV-82 | Direct fluent template substitutions use the explicit culture supplied by the context, or invariant culture for legacy calls. Error codes do not depend on culture; existing message provider delegates and final custom messages are unchanged. |
| CV-83 | Context propagation to child/generated/Mediator validators, property-path selection, dependent rules and performance measurement are left to follow-up work. |


## Top-level generic contract generation (EVO-303a)

| ID | Requirement |
|----|-------------|
| CV-84 | A top-level generic contract declaration generates a validator with the same generic parameters and compatible constraints. The consumer closes the type; no runtime discovery is used. |
| CV-85 | Generic arity is included in collision checks and deterministic source hint identity. Nongeneric validator names/hints remain unchanged. |
| CV-86 | Generic property rules are based on statically declared types and valid constraints. Unsupported rules and ref-like shapes/constraints produce explicit diagnostics rather than invalid source. |
| CV-87 | Generic child composition and composed injected dependencies remain separate work. |

## Nested contract generation (EVO-303b)

| ID | Requirement |
|----|-------------|
| CV-88 | A contract nested in accessible partial class/struct/record containing declarations generates a validator sibling in the same scope. The contract itself need not be partial. |
| CV-89 | Every containing type retains its kind, accessibility, generic parameters and constraints. The nested contract retains its own arity and constraints. Collision diagnostics and source hints include all containing scopes and arities; top-level identities are unchanged. |
| CV-90 | Non-generic nested contracts support existing automatic object/collection composition. Generic child composition, including a type in a generic containing scope, remains explicit and diagnostic; automatic injected child composition remains unsupported. Inaccessible nested declarations, non-partial containers, file-local and ref-like shapes produce RESULTCONTRACT001. |

## Explicit injected child generation (EVO-303c)

| ID | Requirement |
|----|-------------|
| CV-91 | For a DI-bearing child generated in the same compilation, the parent constructor accepts its concrete generated validator once per constructed symbol across direct and collection edges. Direct injected-rule parameter order and existing dependency-free source snapshots remain unchanged. |
| CV-92 | Closed generic injected child types preserve their constructed type and containing arguments. Dependency-free generic automatic composition retains the existing diagnostic. |
| CV-93 | Inaccessible or unresolvable injected constructor dependencies and DI constructor cycles produce RESULTCONTRACT008 without emitting invalid parent source. No DI registration, service location, inferred lifetime, runtime reflection or new runtime interface is introduced. Existing child order, paths and async cancellation remain unchanged. |
