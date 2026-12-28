# ResulTus.Mapper changelog

All notable changes to `ResulTus.Mapper` are documented in this file.

## [Unreleased]

## [1.4.0] - 2026-12-28

### Added

- Add the opt-in `[MapFallible]` method marker for Result-returning creation mappings.

## [1.3.0] - 2026-12-26

### Added

- Opt-in strict readable root source coverage via `[MapStrictSource(true)]`, with method-level override.
- Opt-in strict writable target coverage via `[MapStrictTarget(true)]`, with method-level override.

## [1.2.0] - 2026-12-26

### Documentation

- Document structural query projections in the paired generator, with no runtime API changes.

### Added

- Add the opt-in `[MapSkipNull]` update attribute and document condition semantics on existing targets.

## [1.1.1] - 2026-12-25

### Documentation

- Clarify the paired generator's recursive graph, collection count and converted dictionary-key
  collision semantics. The runtime attributes and package API are unchanged.

## [1.1.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-mapper/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.0.0] - 2026-12-23

### Changed

- `MapPropertyAttribute` accepts dotted source property paths (for example
  `Customer.Address.City`) handled by `ResulTus.Mapper.SourceGenerators`.
- Documentation covers the dictionary and set mapping supplied by
  `ResulTus.Mapper.SourceGenerators`.
- Documentation covers public field mapping, `init`/`required` targets and nullable top-level
  source handling supplied by `ResulTus.Mapper.SourceGenerators`.
- Documentation covers the built-in enum/string conversions supplied by
  `ResulTus.Mapper.SourceGenerators`.
- Documented measured Mapper benchmarks against Mapster 10.0.16 and hand-written mapping; the
  benchmark project carries Mapster only as a reference.

## [0.1.0] - 2026-12-22

### Added

- `MapperAttribute` for partial mapper classes implemented by `ResulTus.Mapper.SourceGenerators`.
- Method-level declarative attributes: `MapPropertyAttribute`, `MapIgnoreSourceAttribute`,
  `MapIgnoreTargetAttribute`, `MapConditionAttribute` and `MapConverterAttribute`.
- Attribute argument validation and read-only configuration properties.
