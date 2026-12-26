# ResulTus.Mediator changelog

All notable changes to `ResulTus.Mediator` are documented in this file.

## [Unreleased]

## [1.11.0] - 2026-12-26

### Added

- Opt-in sequential notification exception collection through `ICollectingNotificationPublisher`,
  with deterministic order and cancellation propagation; the default publish API stops first.

- Opt-in typed streaming pipeline behaviors with generated generic closure, ordering, module
  and request filtering, lazy enumeration, effective cancellation and early disposal.

## [1.10.0] - 2026-12-26

### Added

- Opt-in compile-time pipeline behavior and decorator filtering by request marker, with inclusion,
  exclusion and diagnostics; unmatched components are never registered for that request.

- Opt-in typed mediator module membership and composition-root inclusion/exclusion, with unchanged
  automatic composition when not selected and filtered compile-time registration when selected.

## [1.9.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-mediator/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.8.0] - 2026-12-22

### Added

- Wrapped-response templates for open generic behaviors and decorators: the first type parameter is
  the request and the interface response may be built from the remaining type parameters, such as
  `IPipelineBehavior<TRequest, Result<TSuccess, TError>>` or
  `IPipelineBehavior<TRequest, Result<TSuccess>>`. The generator closes the component per matching
  handler and skips non-matching responses.
