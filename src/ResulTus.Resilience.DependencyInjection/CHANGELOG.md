# ResulTus.Resilience.DependencyInjection changelog

All notable changes to `ResulTus.Resilience.DependencyInjection` are documented in this file.

## [Unreleased]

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
