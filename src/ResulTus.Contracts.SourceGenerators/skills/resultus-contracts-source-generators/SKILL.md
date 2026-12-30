---
name: resultus-contracts-source-generators
description: "Trigger: ResulTus.Contracts.SourceGenerators, RESULTCONTRACT, generated validator, [Contract]. Emit compile-time validators and fix contract diagnostics."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when `[Contract]` validation is not generating the expected validator, when fixing `RESULTCONTRACT001`-`RESULTCONTRACT008`, or when choosing between generated and fluent contracts.

## Hard Rules

- Use the stock .NET 11 SDK (`11.0.x`, Roslyn 5.12 or later), even when the application targets .NET 8–10; older stock compilers skip the versioned analyzer asset. Check `dotnet --version` before diagnosing missing generation or diagnostics.
- Reference both `ResulTus.Contracts` and `ResulTus.Contracts.SourceGenerators`; the generator reads attributes and interfaces from the runtime package.
- For each `[Contract]` type the generator emits a same-scope sibling `<Type>Validator` with `public static readonly <Type>Validator Instance` unless injected rules force constructor injection.
- A contract with any `IAsyncContractRule<T>` generates `IContractAsyncValidator<Type>` and `ValidateAsync(instance, cancellationToken)`; callers must await it.
- `[ContractRule(typeof(Rule), Inject = true)]` requires a class rule resolved from DI through the generated validator constructor; no static `Instance` is emitted. Injected child validators are explicit generated parent constructor dependencies, deduplicated by constructed child type across properties and collections; register compatible lifetimes yourself. No static parent Instance or service locator is generated.
- Generated validation runs without reflection: the contract itself need not be partial; containing declarations must be partial for nested contracts. Never add runtime rule discovery.
- Properties, including readable inherited ones, are validated in ordinal name order. Overrides
  use the nearest declaration of each validation attribute kind and preserve undeclared base rules;
  hiding a distinct validated base property is diagnosed. Nested contracts and collections produce
  `Parent.Child` and `Parent[index]` fields.
- Range rules reject NaN. Async validators check cancellation even if a custom rule ignores its token.

Use `<Contract>Validator<T,...>` for top-level generic contracts. Constraints are emitted from
the declaration; instantiate the closed validator explicitly. Bare generic parameters support
null/required and equality checks; ordering requires a comparable constraint, and range/length
require statically supported concrete property types. For a nested contract, use the sibling validator inside each accessible partial class, struct or record container, e.g. `Host<T>.InputValidator<U>`; containing constraints and arities are preserved. Do not rely on runtime discovery of
generic child contracts; dependency-free generic child composition remains unsupported. Constructed generic DI-bearing children are supported through explicit validator arguments.

## Decision Gates

| Symptom | Fix |
| --- | --- |
| `RESULTCONTRACT001` | Make the type non-static, non-ref-like and not file-local; make enclosing class/struct/record declarations partial and accessible for a nested contract. Generic declarations and constructed DI-bearing children are supported, dependency-free generic child composition and ref-like constraints are not. Rename reserved type parameter names or hiding properties, or use an override to preserve base rules |
| `RESULTCONTRACT002` | Use non-negative length bounds on a string/array/countable collection with MinLength <= MaxLength |
| `RESULTCONTRACT003` | Use numeric range bounds fitting the property type with min <= max |
| `RESULTCONTRACT004` | Compare against an existing accessible same-type property; ordering requires `IComparable` |
| `RESULTCONTRACT005` | Make the rule accessible, non-abstract, non-generic and implement `IContractRule<TProperty>` or `IAsyncContractRule<TProperty>` |
| `RESULTCONTRACT006` | Rename or remove the colliding `<Type>Validator` type |
| `RESULTCONTRACT007` | Move attributes to readable public or internal non-static properties |
| `RESULTCONTRACT008` | Check injected child accessibility, same-compilation generated validator availability, rule constructor and constructor cycle; register services explicitly at compatible lifetimes |

## Execution Steps

1. Mark the type `[Contract]` and add only the attributes/rules it needs.
2. Implement custom rules as `IContractRule<TProperty>` or `IAsyncContractRule<TProperty>`.
3. For an injected child, pass/register its concrete generated validator once in the parent constructor; use directly constructed closed validators for dependency-free generic child shapes.
4. Build and resolve every diagnostic by id.
5. Use `TypeValidator.Instance.Validate(instance)` for sync contracts, `await TypeValidator.Instance.ValidateAsync(instance, token)` for async contracts without injected rules, and a DI-constructed validator instance for `Inject = true` rules.

## Output Contract

Return the corrected contract declaration, the validator call shape, and any diagnostic fixes by exact id. Do not suggest runtime reflection or assembly scanning.

## References

No additional local files; this skill is self-contained.
