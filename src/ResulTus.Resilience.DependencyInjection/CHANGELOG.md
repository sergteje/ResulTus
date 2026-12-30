# ResulTus.Resilience.DependencyInjection changelog

All notable changes to `ResulTus.Resilience.DependencyInjection` are documented in this file.

## [Unreleased]

## [1.2.0] - 2026-12-30

### Added

- Opt-in typed named startup batch registration with first-field diagnostics for each invalid
  policy, no partial registration, no option values in diagnostics, and unchanged existing keys.
- Explicit direct declaration of the existing Core runtime dependency at the 1.9.0 minimum,
  required by the new typed Result signature.

## [1.1.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-resilience-dependencyinjection/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.0.0] - 2026-12-23

### Added

- `ResilienceOptions`, `IOptions<ResilienceOptions>` and `IConfigurationSection` overloads for the
  default, named and per-request registrations.
- Per-request scoping: `AddResiliencePolicy<TRequest>` overloads register a keyed singleton under
  `typeof(TRequest)` so each request type owns its circuit breaker and rate limiter.
- Optional dependency references on `Microsoft.Extensions.Configuration.Abstractions`,
  `Microsoft.Extensions.Configuration.Binder` and `Microsoft.Extensions.Options`.
- Stable 1.0.0 release.

## [0.2.0] - 2026-12-23

### Added

- `AddResiliencePolicy(factory)` and `AddResiliencePolicy(name, factory)` overloads taking a
  `Func<IServiceProvider, ResiliencePolicy>`, building the singleton lazily on first resolution
  from the resolving provider with first-registration-wins semantics.

## [0.1.0] - 2026-12-21

### Added

- `AddResiliencePolicy(configure)` for the default `ResiliencePolicy` singleton.
- `AddResiliencePolicy(name, configure)` and `AddResiliencePolicy(name, policy)` for named keyed
  singletons using keyed DI services from .NET 8+.
- Only `Microsoft.Extensions.DependencyInjection.Abstractions` is referenced; no Polly or
  `Microsoft.Extensions.Resilience` dependency.
