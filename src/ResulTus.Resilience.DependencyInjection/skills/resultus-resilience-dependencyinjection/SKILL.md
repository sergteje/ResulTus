---
name: resultus-resilience-dependencyinjection
description: "Trigger: ResulTus.Resilience.DependencyInjection, AddResiliencePolicy, keyed policy, ResilienceOptions. Register Resilience policies in DI."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when registering `ResulTus.Resilience` policies in `Microsoft.Extensions.DependencyInjection` as default, named/keyed, per-request, factory or options/configuration-built policies.

## Hard Rules

- Register with `AddResiliencePolicy` / `AddResiliencePolicy(name, ...)`; registration uses `TryAddSingleton`/`TryAddKeyedSingleton`, so the first registration wins and duplicates are ignored.
- Default policy `AddResiliencePolicy(...)` resolves `ResiliencePolicy`; named policies resolve with `GetRequiredKeyedService<ResiliencePolicy>("name")`.
- Per-request policies use `AddResiliencePolicy<TRequest>(...)` and resolve with `GetRequiredKeyedService<ResiliencePolicy>(typeof(TRequest))` so each request type keeps its own circuit breaker and rate limiter.
- Factories `AddResiliencePolicy(factory)` build lazily on first resolution; configure/options overloads build eagerly. Use a singleton/long-lived scope for policies holding state (circuit breaker, rate limiter).
- `IOptions<ResilienceOptions>` passes `options.Value` to `ResiliencePolicyBuilder.Configure`; `IConfigurationSection` binds options and is annotated for trimming/Native AOT because binding uses reflection and dynamic code.
- For opt-in typed startup validation across named policies, `TryAddNamedResiliencePolicies` reports the first recognized invalid field per policy and adds no descriptors on validation failure. Use non-secret keys: diagnostics contain policy key and fixed field name only, not option values or exception text. Existing keys still win, and no reload occurs.
- This package directly declares `ResulTus` Core (minimum 1.9.0 for the typed Result contract), `ResulTus.Resilience`, and the existing Microsoft DI/configuration/options dependencies; do not introduce Polly or Microsoft.Extensions.Resilience.

## Decision Gates

| Registration need | Overload |
| --- | --- |
| Default singleton from builder | `AddResiliencePolicy(configure)` |
| Named/keyed singleton | `AddResiliencePolicy(name, configure)` or `(name, policy)` |
| Lazy factory | `AddResiliencePolicy(factory)` / `(name, factory)` |
| Options object | `AddResiliencePolicy(options)` / `(IOptions<ResilienceOptions>)` |
| Configuration section | `AddResiliencePolicy(IConfigurationSection)` with trimming awareness |
| Validate and register typed named batch | `TryAddNamedResiliencePolicies(policies)` |
| Per request type | Generic `AddResiliencePolicy<TRequest>(...)` overloads |

## Execution Steps

1. Register `ResiliencePolicy` in the composition root using the matching overload.
2. For config sections enable configuration binding and keep the trimming/AOT warning in mind.
3. Inject default `ResiliencePolicy` or resolve keyed/per-request policies where consumed.
4. Pass the operation and caller cancellation token to `ExecuteAsync`/`ExecuteValueTaskAsync`.
5. Keep options shared and validated; invalid options throw `ArgumentOutOfRangeException` like the builder.

## Output Contract

Return DI registration and resolution code with the correct lifetime/key and an explicit note about eager versus lazy construction and trimming for configuration binding.

## References

No additional local files; this skill is self-contained.
