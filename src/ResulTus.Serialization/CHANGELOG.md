# ResulTus.Serialization changelog

All notable changes to `ResulTus.Serialization` are documented in this file.

## [Unreleased]

## [1.10.0] - 2026-12-26

### Added

- Independent opt-in Error read policies for recognized duplicate members and unknown members,
  with compatible defaults and unchanged wire bytes. Registration and metadata-bound Result<T>
  constructors support strict embedded Error reading without changing typed payload converters.

## [1.9.1] - 2026-12-25

### Changed

- Document the boundary between strict Result envelope validation and the compatible nested Error reader.

## [1.9.0] - 2026-12-25

### Added

- Opt-in strict Result envelope validation for unit, generic and typed converters, including the source-generated metadata route. Duplicate, unknown and conflicting envelope fields are rejected before payload deserialization; default reading and the wire format remain compatible.

## [1.8.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-serialization/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

