# ResulTus.SourceGenerators changelog

All notable changes to `ResulTus.SourceGenerators` are documented in this file.

## [Unreleased]

## [1.10.0] - 2026-12-30

### Added

- Opt-in factory-scoped error metadata catalogs: code and category, ordinal lookup, immutable entries, and diagnostics for category conflicts or reserved names. No Core changes.

## [1.9.3] - 2026-12-25

### Fixed

- Preserve partial interface containers when generating error factories and error code catalogs.
  Covers ordinary and generic partial interfaces (#206, #209).

## [1.9.2] - 2026-12-25

### Fixed

- Distinguish generic containers in factory and Codes file names. Report RESULTGEN001 for
  generic methods and omit their unsupported entries from Codes.

## [1.9.1] - 2026-12-25

### Fixed

- Encode control characters in error codes and templates and preserve escaped factory identifiers.

## [1.9.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-source-generators/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.8.0] - 2026-12-23

### Added

- `[ResultErrors]` validation: `RESULTGEN002` for a message placeholder that is not a parameter,
  `RESULTGEN003` for a duplicate error code and `RESULTGEN004` for overloaded factories that
  declare different codes.
- Generated `<MethodName>Code` string constants per `[ResultErrors]` type.
