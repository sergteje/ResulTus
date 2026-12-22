# ResulTus.Mediator.SourceGenerators changelog

All notable changes to `ResulTus.Mediator.SourceGenerators` are documented in this file.

## [Unreleased]

## [1.8.0] - 2026-12-22

### Added

- Open generic behavior and decorator response templates: the first type parameter is the request
  and the interface response may be built from the remaining type parameters. The generator
  unifies the template against each handler response, closes the component with the matched type
  arguments and skips non-matching handlers; `RESULTMED003` covers unbound parameters and nested
  generic components.
