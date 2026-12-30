# Contracts

`ResulTus.Contracts` validates without reflection in two ways: derive from `ContractValidator<T>`
and declare rules in its constructor, or mark a type with `[Contract]` to generate its validator
at compile time. Both approaches return `Result<T, ValidationErrors>`.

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
- `ResulTus.Contracts` supports fluent constructors and compile-time generation. Neither route
  uses reflection or runtime rule discovery, and neither requires Mediator.

## Writing a fluent validator

Derive from `ContractValidator<T>` and register rules in its constructor.
`RuleFor(x => x.Request.Email)` reports the field as `Request.Email`. For a selector that is not
a member-access chain, such as `x => x.Name.Trim()`, pass `propertyName` explicitly;
`OverridePropertyName` can rename a registered chain. `When` and `Unless` apply to the rule
immediately before them.
Rules run in declaration order and collect all issues by default. `Cascade(CascadeMode.Stop)`
stops the current chain on its first failure; class-level cascade controls the next chain.

Use `ValidateAsync` for validators containing `MustAsync`, even when a condition would skip that
rule. `Validate` rejects such a validator rather than silently ignoring async rules.

## Explicit rule dependencies

Use `WithRuleId("start")` to identify a preceding rule and `DependsOn("start")` on a later
rule that must run only after it succeeds. For a date range, declare the required start check
before the end-date comparison. More than one prerequisite can be supplied; repetitions
refer to the same outcome, never to repeated rule execution. Both modifiers apply to the
last rule of a property or collection builder. An unnamed dependent may be a terminal rule.

Identities are nonblank, ordinal strings unique within a configured validator (including
all its rule sets). They must refer to an earlier rule in existing chain and rule execution
order. Configuration is checked before that validator executes; duplicate, missing, self,
forward or cyclic references are invalid configuration and throw
`InvalidOperationException`. No scheduler, reflection or dynamic dependency inference is
involved. Every concrete fluent child validator, and each collection element execution,
has its own identity namespace and outcome ledger.

A dependent's prerequisites are checked before its own conditions, getter and rule
callback. If any prerequisite failed (including a transitively blocked rule), the dependent
is skipped without duplicating the original issue; unrelated eligible rules retain their
usual order and cascade behavior. A selected dependent with an unevaluated prerequisite
(for example a rule excluded by field selection, a named rule set or a false condition)
returns one typed `Contract.DependencyUnavailable` issue at its own field path rather than
implicitly including the prerequisite. Actual failed prerequisites take precedence over
unevaluated ones. When no eligible rule can run, a dependency-bearing chain need not
evaluate its chain condition. If a condition prevents an otherwise eligible prerequisite
from running, it remains unevaluated.

The established full validation and field-selection APIs are unchanged; dependencies do
not override cascade, rule sets or path selection. Cancellation and original predicate
exceptions propagate. Use the async API for validators that declare any async rules. A
configured validator without explicit dependency metadata keeps the established rule behavior
and uses no dependency ledger; the outcome dictionary is allocated only when a named rule executes.

## Selecting fluent property paths

Use the additive `ValidateSelected` or `ValidateSelectedAsync` method for PATCH-like forms.
The names refer to configured field paths (including any explicit property names or overrides),
not runtime reflection. For example, pass `["Address.PostCode", "Lines[0].Sku"]`; select
`Address` for its entire subtree, or `Lines[*].Sku` for that leaf across non-null elements.
An ordinal canonical path is a dot-separated sequence of identifier names, with optional
zero-based integer indexes or `[*]` after a name. Leading zero indexes are not canonical.
Duplicates are evaluated once and result order is the existing rule and collection order,
not the order of the selection list.

A selected leaf does not execute sibling chains or ancestor property-level rules (for example,
a collection length check), although the ancestor's getter and child traversal conditions can
still be needed to reach it. A selected whole parent runs the same rules as full validation
for that subtree, including its configured null and cascade behavior. Arbitrary interface or
generated child validators are whole-only; use concrete fluent `SetValidator` or `ChildRules`
for descendant selection. A selected custom rule retains its own reported issue fields.
A collection wildcard checks the selected field across reached non-null elements; enumerating
an enumerable to reach its indexes is still necessary.

An empty list or malformed path fails before validation with `Contract.SelectionInvalid`.
An otherwise successful selection fails with `Contract.SelectionNotFound` if a path reaches
no selected fluent rule (unknown property, invalid index, null ancestor, empty collection
or a descendant of an opaque validator). A path blocked by a parent rule-set/condition can
also be unresolved. An exact leaf whose own condition skips it is a reached rule. Existing
rule failures and cascade behavior take precedence over unresolved-path reporting; no
unresolved selection is converted into a successful result. These are validation failures,
not exceptions. This API is not an implicit authorization or completeness check for an entire
contract: callers still choose which paths they intend to validate.

Use the contextual variants `ValidateSelectedWithContext` and
`ValidateSelectedAsyncWithContext` when rules need caller data or culture. Optional rule-set
names retain the usual root selection; fluent children retain their default rule sets.
As with full validation, a synchronous call requires a validator without asynchronous rules.
Cancellation propagates instead of becoming a validation error. Every selection is copied and
owned by the execution, not stored in a configured validator. Existing full validation and
validator interfaces have not changed.

### Fluent rule catalog

| Rule | Applies to | Default code | Default message |
| --- | --- | --- | --- |
| `NotNull` | any | `Contract.NotNull` | `'{PropertyName}' must not be null.` |
| `NotEmpty` | any | `Contract.NotEmpty` | `'{PropertyName}' must not be empty.` |
| `Length(min,max)` / `MinimumLength` / `MaximumLength` | string, array, collection | `Contract.Length` / `Contract.MinimumLength` / `Contract.MaximumLength` | `'{PropertyName}' must have a length between {MinLength} and {MaxLength}. Actual: {TotalLength}.` / `'{PropertyName}' must have a minimum length of {MinLength}. Actual: {TotalLength}.` / `'{PropertyName}' must have a maximum length of {MaxLength}. Actual: {TotalLength}.` |
| `EmailAddress` | string | `Contract.EmailAddress` | `'{PropertyName}' must be an email address.` |
| `Matches(pattern[, options])` | string | `Contract.Matches` | `'{PropertyName}' must match '{Pattern}'.` |
| `GreaterThan` / `GreaterThanOrEqualTo` / `LessThan` / `LessThanOrEqualTo` | `IComparable` | `Contract.<RuleName>` | `'{PropertyName}' must be greater than (or equal to / less than / less than or equal to) '{ComparisonValue}'.` |
| `InclusiveBetween` / `ExclusiveBetween` | `IComparable` | `Contract.InclusiveBetween` / `Contract.ExclusiveBetween` | `'{PropertyName}' must be between {From} and {To}.` (`(exclusive)` suffix for exclusive) |
| `Equal` / `NotEqual` | any | `Contract.Equal` / `Contract.NotEqual` | `'{PropertyName}' must be equal to '{ExpectedValue}'.` / `must not be equal` |
| `Must` / `MustAsync` | non-null value | `Contract.Must` / `Contract.MustAsync` | `'{PropertyName}' is invalid.` |
| `IsInEnum` | enum / nullable enum | `Contract.IsInEnum` | `'{PropertyName}' must be a defined value of '{ExpectedValue}'.` |
| `IsEnumName<TEnum>()` | string | `Contract.IsEnumName` | `'{PropertyName}' must be a valid name of '{ExpectedValue}'.` |
| `PrecisionScale(precision,scale[,ignoreTrailingZeros])` | decimal / nullable decimal | `Contract.PrecisionScale` | `'{PropertyName}' must have a precision of at most {Precision} digits and a scale of at most {Scale} decimal places.` |
| `Custom` / `CustomAsync` | any | `Contract.Custom` / `Contract.CustomAsync` | supplied by the rule context |
| `SetValidator` / `ChildRules` | nested object or collection | child codes | child messages, with parent-prefixed fields |

Every code is overridable with `WithErrorCode`; every message is overridable with
`WithMessage(string)`, `WithMessage(string, params object?[])`, `WithMessage(Func<T,string>)` or
`WithMessage(Func<T,TProperty,string>)`. `WithMessage` and `WithErrorCode` bind to the preceding
rule only. `OverridePropertyName` renames the whole property chain. Nullable values skip value
rules (`Length`, comparisons, `EmailAddress`, `Matches`, `Must`, `IsInEnum`, `IsEnumName`,
`PrecisionScale`, custom rules) unless a null rule (`NotNull`/`NotEmpty`) is declared in the same
chain.

`RuleForEach` collection-level rules (`NotNull`, `NotEmpty`, `Length`, `MinimumLength`,
`MaximumLength`, `Must`, `MustAsync`) inspect the collection itself; `ChildRules` validates each
non-null element in ascending index order and prefixes fields (`Items[0].Id`). `RuleFor(...)`
collection child rules are not inferred by C# from an untyped lambda; use `RuleForEach` for
collection element children and `RuleFor(x => x.Child).ChildRules(...)` for a nested object.
`SetValidator` accepts sync, async, and fluent/generated validator instances plus factories;
nullable reference properties and nullable value types are unwrapped before calling the child
validator. `ChildRules` also works on `RuleFor(x => x.Address).ChildRules(address => ...)` and on
`RuleForEach(...).ChildRules(...)`.

`When`/`Unless` on a rule chain control the preceding rule and compose with validator-level
`When(condition, action)` / `Unless(condition, action)` using AND semantics. Conditions run lazily
during validation and are evaluated at most once per validation call for a shared predicate.
`Cascade(CascadeMode.Stop)` stops the current chain after its first failure; `RuleLevelCascadeMode`
and `ClassLevelCascadeMode` configure the defaults. Validation order is declaration order; nested
child issues are appended at the parent rule position and collection elements ascend by index.

`RuleSet(name, action)` declares rules that run only when selected. `Validate(instance)` runs
rules outside any rule set; `Validate(instance, "Create")` and
`ValidateAsync(instance, token, "Create")` run only the matching named sets. `Custom` /
`CustomAsync` receive a `ContractRuleContext<T,TProperty>` whose `AddFailure(message, errorCode,
propertyName)` records explicit failures in cascade order; an explicit relative property path is
matched inside the current chain prefix.

### Caller data and explicit culture

Use a typed `ContractValidationContext<TData>` on one execution when a direct property rule
needs caller-specific information, such as a limit or tenant policy. Configure the validator
once without capturing the individual caller's data:

```text
RuleFor(x => x.Amount)
    .MustWithContext<decimal>((_, amount, context) => amount <= context.Data)
    .WithMessage("Amount {PropertyValue} exceeds limit.")
    .WithErrorCode("Amount.Limit");
```

From the caller, use `validator.ValidateWithContext(model, new ContractValidationContext<decimal>(100m, culture))`,
where `culture` is a `CultureInfo` such as `CultureInfo.GetCultureInfo("es-ES")`.
For async predicates use `MustAsyncWithContext<TData>((model, value, context, token) => ...)`
and `ValidateAsyncWithContext(model, context, token)`. Existing optional trailing rule-set names work
with both contextual entry points. Contextual rules follow normal ordering, cascade, and message
modifier behavior. Missing or differently typed context throws `InvalidOperationException` when an
opt-in rule is reached (including null values); no rule is silently bypassed. Put contextual rules
in named rule sets when the context-free default execution should exclude them.

The context exposes read-only `Data` and a read-only culture snapshot; caller data is not cloned,
so it must be immutable or safe to share. Direct-chain message template substitutions use that
culture without mutating ambient thread culture. Codes are unchanged by culture. The existing
message provider and final delegate/custom messages are unchanged; this does not automatically
translate messages. Context-free validation still formats using invariant culture.

The contextual API also forwards caller data and culture to fluent object `ChildRules`,
collection element `ChildRules`, and concrete fluent `SetValidator` instances/factories.
Every child execution has its own condition cache and runs its default chains: parent rule-set
selection controls only the parent chains, as before. Arbitrary interface validators, generated
validators and Mediator retain their context-free contracts. Property-path filtering and
dependent-rule selection are separate future work.

### Message templates and localization

Templates accept `{PropertyName}`, `{PropertyValue}`, `{MinLength}`, `{MaxLength}`,
`{TotalLength}`, `{ComparisonValue}`, `{From}`, `{To}`, `{ExpectedValue}`, `{Precision}`, `{Scale}`,
`{Pattern}` and positional `{0}`, `{1}`, ... arguments supplied to `WithMessage(message, args)`.
Literal braces are written `{{` and `}}`; unknown placeholders remain literal.

Set `protected Func<string,string,string?>? MessageProvider` in a derived validator constructor
to localize a template by rule code; return `null` to keep the original. The hook receives the
final code (including `WithErrorCode`) and template, then placeholders are formatted after
localization. Delegate messages (`Func<T,string>`, `Func<T,TProperty,string>`) are already final
and bypass the provider.

```csharp
using System.Collections.Generic;
using ResulTus;
using ResulTus.Contracts;

public sealed class ContractFluentSignUpValidator : ContractValidator<ContractFluentSignUp>
{
    public ContractFluentSignUpValidator()
    {
        RuleSet("Create", () =>
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(40);
            RuleFor(x => x.Email).NotEmpty().EmailAddress();
        });
        RuleFor(x => x.Code).Custom((value, context) =>
        {
            if (value != "ABC")
            {
                context.AddFailure("Code must be ABC", "CODE_INVALID");
            }
        });
        RuleForEach(x => x.Tags).MaximumLength(3)
            .ChildRules(tag => tag.RuleFor(x => x.Code).NotEmpty());
    }
}

public sealed class ContractFluentSignUp
{
    public string? Name { get; set; }

    public string? Email { get; set; }

    public string? Code { get; set; }

    public List<ContractFluentTag>? Tags { get; set; }
}

public sealed class ContractFluentTag
{
    public string? Code { get; set; }
}
```

### Testing validators

`ResulTus.Testing` versions the fluent/generated validation assertions alongside the result
assertions. Call `TestValidate` (or `TestValidateAsync`) and assert on a field by selector or path:

```csharp
using ResulTus.Testing;

var fluentResult = new ContractFluentSignUpValidator().TestValidate(
    new ContractFluentSignUp { Name = "", Email = "ann@example.test", Code = "ABC" });

fluentResult.ShouldHaveValidationErrorFor(x => x.Name)
    .WithMessage("'Name' must not be empty.")
    .WithErrorCode("Contract.NotEmpty");
fluentResult.ShouldNotHaveValidationErrorFor(x => x.Email);
```

### Migration map from FluentValidation

| FluentValidation | `ResulTus.Contracts` |
| --- | --- |
| `AbstractValidator<T>` | `ContractValidator<T>` |
| `RuleFor(x => x.Prop)` | `RuleFor(x => x.Prop)` (a `Func` getter, no expression compilation) |
| `RuleForEach(x => x.Items)` | `RuleForEach(x => x.Items)` |
| `ChildRules` / `SetValidator` | same names; collection element rules use `RuleForEach(...).ChildRules(...)` |
| `When` / `Unless` / `Cascade` / `OverridePropertyName` | same names |
| `WithMessage` / `WithErrorCode` | same names |
| `Custom` / `CustomAsync` | `Custom` / `CustomAsync` with `ContractRuleContext<T,TProperty>` |
| `Must` / `MustAsync` | same names with `ValueTask` and `CancellationToken` |
| `TestValidate` / `ShouldHaveValidationErrorFor` | `ResulTus.Testing.TestValidate` / `ShouldHaveValidationErrorFor` |
| `ValidateAsync` | `ValidateAsync` (throws from `Validate` if an async rule exists) |
| `RuleSet` | `RuleSet`, selected with `Validate(instance, "Set")` |

Rules not listed in the table above are outside the documented parity matrix. See
[the Contracts migration guide](contracts-migration.md) for the Arquitectura Weather → Auth →
DataTable plan and the removal checklist for FluentValidation packages.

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
null reference contract, evaluates accessible public or internal properties (including inherited
ones) in ordinal name order, and collects every violation. An override is one property slot:
the nearest declaration of each validation attribute kind wins, while undeclared kinds retain
the base rule. All repeatable attributes of a kind on that nearest declaration are kept.
An inherited comparison resolves its other property in the declaration carrying the attribute.
Hiding a distinct validated base property reports `RESULTCONTRACT001` rather than silently
discarding a rule or producing ambiguous field names:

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
| `[ContractRange(min, max)]` | numeric (`sbyte`..`ulong`, `float`, `double`, `decimal`, nullable) | inclusive bounds; NaN is rejected; nullable values are checked only when present. |
| `[ContractCompare(other, comparison)]` | property vs another property | `Equal`/`NotEqual` use `EqualityComparer<T>.Default`; ordering uses `Comparer<T>.Default.Compare`. |
| `[ContractRule(typeof(Rule))]` | any property | instantiates the rule once and calls `IContractRule<T>.TryValidate`; an `IAsyncContractRule<T>` instead makes the contract generate an async validator. `Inject = true` resolves the rule from DI through the validator constructor. |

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

A rule implementing `IAsyncContractRule<T>` returns `ValueTask<ContractRuleOutcome>` and receives
the caller's `CancellationToken`; a contract with at least one async rule generates an
`IContractAsyncValidator<T>` whose `ValidateAsync(instance, cancellationToken)` runs built-in,
synchronous and asynchronous rules (including nested async contracts). The generated async
validator checks cancellation before validation, around rule/nested calls, and before returning;
a canceled token propagates `OperationCanceledException` even if a rule ignores it.
Mark a rule type with
`Inject = true` to resolve it from dependency injection through the generated validator
constructor; the rule type must be a class registered in the container, the validator exposes no
static `Instance`. A parent that composes an injected child also requires an explicit constructor dependency on that child's generated validator.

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

## Top-level generic contracts

An annotated top-level generic declaration generates a validator with the same generic arity and
constraints; for example, `[Contract] public sealed class Envelope<T>` generates
`EnvelopeValidator<T>`. Consumers explicitly instantiate the closed validator for their use
case (`EnvelopeValidator<string>.Instance` or `EnvelopeValidator<int>.Instance`).
Class, nullable class, value-type, unmanaged, notnull, base/interface/dependent and constructor
constraints are retained and enforced by the compiler. Existing accessible inheritance and
async/injected rule behavior still apply.

Rules are selected from the statically declared property types. A required unconstrained
type parameter rejects null; only a statically string-valued property receives whitespace
validation. Equality is supported for matching type parameters, and ordering requires a
matching comparable constraint. Numeric ranges and length rules on bare type parameters are
not supported; use concrete supported types (for example `List<T>` for length). Generic child
contracts in automatic nested/collection composition and ref-like types or
constraints remain separate work and receive diagnostics where unsupported. Generic validators
with the same base name at different arities produce separate deterministic source files.

## Nested generated contract declarations

A contract declared inside an accessible partial class, struct or record has a generated
sibling validator: `Requests.InputValidator.Instance` validates `Requests.Input`.
If the containing type is generic, use the matching closed type (for example
`Requests<string>.InputValidator.Instance`). The contract itself may be non-partial or
generic; all outer containers must be partial, and their type parameters and constraints
are retained. The nested contract and each container must be accessible (public, internal
or protected internal), non-file-local and non-ref-like. Existing top-level validator names
are unchanged; each nested validator's identity includes every containing scope and arity.

Non-generic nested declarations can be composed automatically through object or collection
properties. Dependency-free generic child composition retains its existing diagnostic;
use their closed validator directly. A child requiring injected rules is composed through
an explicit generated child-validator constructor parameter, including a constructed generic
child or containing generic type. The parent has no static Instance in this case.

The parent retains its existing direct injected-rule parameters in original order and appends
one concrete validator dependency per distinct constructed child type encountered in ordinal
property order. Direct properties and collections of the same child type share that dependency.
Register each rule, child validator and parent explicitly at compatible lifetimes, or construct
them directly. The generator does not discover or register services, infer lifetimes, resolve
services or capture a scoped dependency in a static field. For example, with injected
`AddressValidator(ScopedAddressRule rule)`, construct the generated parent as
`new OrderValidator(new AddressValidator(rule))` or explicitly register both validators and
their rule in the same scope. Child output paths, order and cancellation are unchanged.
Injected child validators must be accessible and generated in the same compilation; unresolvable
constructor dependencies, including cyclic dependencies, receive RESULTCONTRACT008.

## Diagnostics

| Id | Meaning |
| --- | --- |
| `RESULTCONTRACT001` | Unsupported contract shape, including a distinct hidden validated base property. The type must be non-static, non-ref-like and not file-local; nested types need accessible partial class/struct/record containers. Dependency-free generic child composition and reserved generated names receive this diagnostic. |
| `RESULTCONTRACT002` | Length rule needs a non-negative value on a string, array or countable collection; MinLength <= MaxLength. |
| `RESULTCONTRACT003` | Range rule needs a numeric property, minimum <= maximum and bounds that fit the type. |
| `RESULTCONTRACT004` | Compare rule needs an existing accessible same-type property; ordering needs `IComparable`. |
| `RESULTCONTRACT005` | Rule type must be accessible, non-abstract, non-generic, implement `IContractRule<TProperty>` or `IAsyncContractRule<TProperty>`, and have a parameterless constructor (or, with `Inject = true`, be a class with an accessible constructor). |
| `RESULTCONTRACT006` | Generated `<Type>Validator` name collides with an existing type. |
| `RESULTCONTRACT007` | Validation attribute on a property that is not readable from the generated validator. |
| `RESULTCONTRACT008` | An injected child validator cannot be composed: check accessibility, an available generated child validator, valid injected rule construction and acyclic constructor dependencies. |

## Limitations and AOT

- Contracts are non-static, non-ref-like types, optionally generic and optionally nested within accessible partial containers; validated properties are public or
  internal, non-static and readable from the validator; inherited rules follow the override/hiding
  semantics documented above.
- `[ContractRange]` takes `int` bounds; fractional ranges are not supported.
- Validation materializes issues and call state on failure and allocates call state even on
  success (see the measured section in `docs/performance.md`); it is not a zero-allocation path.
- The generated validators, rule instantiations, fluent rule chains and nested calls are direct
  code, so they run under trimming and Native AOT without reflection or dynamic code generation.
  DI-injected attribute rules rely on the consumer's container to construct them and are not
  supported in automatic child composition. Fluent validators registered through the Mediator DI overloads
  are constructed by the container and may receive dependencies in their constructor; nested
  fluent validators can use `SetValidator(() => child)` or `ChildRules`.
- The fluent API covers the documented rule matrix above, not every FluentValidation feature or
  resource-based localization. Existing FluentValidation validators can continue to use
  `ResulTus.Validation.FluentValidation`. See [the migration guide](contracts-migration.md).

## Mediator integration

`ResulTus.Contracts` stays independent of Mediator. The optional
`ResulTus.Contracts.Mediator` package adds an open generic `ContractValidationBehavior<TRequest,
TResponse>` that the mediator source generator discovers automatically and runs outermost (order
`-1000`). When a request has a registered `IContractValidator<TRequest>` or
`IContractAsyncValidator<TRequest>`, the behavior validates before the handler (awaiting an async
validator with the pipeline token) and short-circuits invalid requests with the mapped failure
response; requests without a validator pass through unchanged. The generic typed-result bridge
`AddContractTypedResultValidation<TRequest, TSuccess, TError>(validator, errorFactory)` lets the
application supply its own error type, such as a request error built from a validation error
factory, without adding a package dependency on that error type.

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
