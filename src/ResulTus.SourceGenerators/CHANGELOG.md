# ResulTus.SourceGenerators changelog

All notable changes to `ResulTus.SourceGenerators` are documented in this file.

## [Unreleased]

## [1.8.0] - 2026-12-23

### Added

- `[ResultErrors]` validation: `RESULTGEN002` for a message placeholder that is not a parameter,
  `RESULTGEN003` for a duplicate error code and `RESULTGEN004` for overloaded factories that
  declare different codes.
- Generated `<MethodName>Code` string constants per `[ResultErrors]` type.
