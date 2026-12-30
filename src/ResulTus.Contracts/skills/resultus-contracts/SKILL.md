---
name: resultus-contracts
description: "Trigger: ResulTus.Contracts, ContractValidator, [Contract], fluent validation, RuleFor, SetValidator, RuleSet. Validate contracts without reflection."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when creating or consuming `ResulTus.Contracts` validators, choosing between `[Contract]` attributes and the fluent `ContractValidator<T>` API, or composing nested/async/custom rules.

## Hard Rules

- Validation returns `Result<T, ValidationErrors>` and never throws `ValidationException` or other exceptions for invalid values; only invalid API arguments/configuration (including missing context for a reached contextual rule), predicates throwing or cancellation propagate.
- Two authoring modes: derive from `ContractValidator<T>` and configure rules in the constructor, or mark a top-level type with `[Contract]` and use `ResulTus.Contracts.SourceGenerators`.
- Top-level generic annotated contracts generate matching constrained generic validators; instantiate their closed types explicitly. Generic child contracts in automatic composition and ref-like types/constraints remain unsupported.
- `RuleFor(x => x.Request.Email)` uses a `Func` getter and derives the path from the caller expression. For computed selectors such as `x => x.Name.Trim()`, pass `propertyName:` explicitly; `OverridePropertyName` renames a chain.
- Default codes are `Contract.<RuleName>` (`Contract.NotEmpty`, `Contract.MaximumLength`, `Contract.EmailAddress`, `Contract.Must`, `Contract.Custom`, ...); override with `WithErrorCode`.
- Use `WithRuleId("required")` / `DependsOn("required")` on the preceding fluent rule for explicit earlier-rule dependencies. IDs are local to one validator; failed prerequisites suppress dependent callbacks without duplicating issues, and skipped/excluded prerequisites produce `Contract.DependencyUnavailable` when the dependent is selected. No implicit path or RuleSet inclusion.
- For intentional partial fluent validation, use `ValidateSelected` / `ValidateSelectedAsync` (context variants when needed). Canonical paths select a parent subtree or only a leaf, including `Lines[0].Sku` and `Lines[*].Sku`; no excluded sibling callback runs. Empty/malformed/unresolved selections fail as typed issues; opaque generated/interface children remain whole-only. Full validation remains the default.
- Rules run in declaration order and collect every issue by default. `Cascade(CascadeMode.Stop)` stops only that chain; `ClassLevelCascadeMode` controls following chains.
- If any async rule exists (`MustAsync`, `CustomAsync`, async nested validator), `Validate` throws `InvalidOperationException`; always use `ValidateAsync` and forward the cancellation token.
- Collection element child rules use `RuleForEach(x => x.Items).ChildRules(item => ...)`; nested object rules use `RuleFor(x => x.Child).ChildRules(...)` or `SetValidator`.
- `RuleSet(name, action)` rules run only when selected with `Validate(instance, "Name")` or `ValidateAsync(instance, token, "Name")`.
- Nullable values skip value rules unless `NotNull`/`NotEmpty` is declared. Annotation rules are evaluated in ordinal name order; nested fields use `Parent.Child` and `Items[0].Child`.
- Use `ContractValidationContext<TData>` with `ValidateWithContext` / `ValidateAsyncWithContext` and opt-in `MustWithContext` / `MustAsyncWithContext` for direct property rules requiring per-call caller data. Context data must be immutable or safe to share; culture is a read-only snapshot for template formatting. Missing or mismatched context on a reached rule throws. Fluent child rules, collection child rules and concrete fluent `SetValidator` instances/factories inherit caller data and culture with independent condition caches and default child rule-set selection. Generated and arbitrary interface validators keep their existing context-free contract.
- Keep validation independent of Mediator unless the request must be validated in the mediator pipeline.

## Decision Gates

| Need | Choose |
| --- | --- |
| Declarative constraints on a DTO | `[Contract]` with `[ContractRequired]`, `[ContractMinLength]`, `[ContractMaxLength]`, `[ContractRange]`, `[ContractCompare]` |
| Reusable custom sync/async code rule | `IContractRule<T>` / `IAsyncContractRule<T>` with `[ContractRule]`; set `Inject = true` for DI |
| Complex or conditional fluent logic | `ContractValidator<T>` with `RuleFor`, `RuleForEach`, `When`/`Unless`, `Custom`/`CustomAsync` |
| Nested object or child validator | `SetValidator` (instance, async, fluent/generated, factory) or `ChildRules` |
| Dictionary-style or rule-set validation | `Validate(instance, ruleSetNames)` |
| Per-call caller data | `ContractValidationContext<TData>` with contextual predicates and entry points |
| Localized messages | `WithMessage` / `WithErrorCode`, or `MessageProvider` returning a localized template |

## Execution Steps

1. Choose the authoring mode; generated validators come from the separate `ResulTus.Contracts.SourceGenerators` package.
2. Declare rules and explicit property paths for computed getters.
3. Add `WithMessage`, `WithErrorCode`, `Cascade`, `When`/`Unless` only on the rule/chain they control.
4. For nested or collection rules use `SetValidator`/`RuleForEach(...).ChildRules(...)` and verify prefixed fields.
5. Use `ValidateAsync` whenever an async rule or async child validator is registered.
6. Expose validators to DI through explicit registration; do not scan assemblies.

## Output Contract

Return a complete validator and call site using the correct result shape, default or overridden codes, cascade behavior and async path. Mention the field prefix convention for nested failures.

## References

No additional local files; this skill is self-contained.

Use `ToContractValidationReport` after any completed fluent validation result to explicitly classify evaluated issues. Technical selection/dependency errors remain blocking. No warning-aware cascade or re-execution is implied.
