# ResulTus.Mediator.SourceGenerators changelog

All notable changes to `ResulTus.Mediator.SourceGenerators` are documented in this file.

## [Unreleased]

## [1.12.0] - 2026-12-26

### Added

- Opt-in sequential notification exception collection through `ICollectingNotificationPublisher`,
  with deterministic order and cancellation propagation; the default publish API stops first.

- Opt-in typed streaming pipeline behaviors with generated generic closure, ordering, module
  and request filtering, lazy enumeration, effective cancellation and early disposal.

## [1.11.0] - 2026-12-26

### Added

- Opt-in compile-time pipeline behavior and decorator filtering by request marker, with inclusion,
  exclusion and diagnostics; unmatched components are never registered for that request.

- Opt-in typed mediator module membership and composition-root inclusion/exclusion, with unchanged
  automatic composition when not selected and filtered compile-time registration when selected.

## [1.10.2] - 2026-12-25

### Fixed

- Reject pipeline behaviors and opted-in decorators implementing multiple interfaces of their kind with RESULTMED003, including referenced assemblies, instead of silently omitting request/response pairs.

## [1.10.1] - 2026-12-25

### Fixed

- Dispatch derived messages before ancestors and report duplicate stream handlers and ambiguous multi-message implementations.

## [1.10.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-mediator-source-generators/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.9.0] - 2026-12-23

### Added

- Constraint-aware closure: open generic behaviors and decorators evaluate generic constraints
  (`class`, `struct`, `unmanaged`, `notnull`, `new()`, base/interface constraints) against the
  closed handler and are skipped when they do not apply.

## [1.8.0] - 2026-12-22

### Added

- Open generic behavior and decorator response templates: the first type parameter is the request
  and the interface response may be built from the remaining type parameters. The generator
  unifies the template against each handler response, closes the component with the matched type
  arguments and skips non-matching handlers; `RESULTMED003` covers unbound parameters and nested
  generic components.
