# ResulTus.Mapper changelog

All notable changes to `ResulTus.Mapper` are documented in this file.

## [Unreleased]

### Changed

- `MapPropertyAttribute` accepts dotted source property paths (for example
  `Customer.Address.City`) handled by `ResulTus.Mapper.SourceGenerators`.
- Documentation covers the dictionary and set mapping supplied by
  `ResulTus.Mapper.SourceGenerators`.
- Documentation covers public field mapping, `init`/`required` targets and nullable top-level
  source handling supplied by `ResulTus.Mapper.SourceGenerators`.
- Documentation covers the built-in enum/string conversions supplied by
  `ResulTus.Mapper.SourceGenerators`.

## [0.1.0] - 2026-12-22

### Added

- `MapperAttribute` for partial mapper classes implemented by `ResulTus.Mapper.SourceGenerators`.
- Method-level declarative attributes: `MapPropertyAttribute`, `MapIgnoreSourceAttribute`,
  `MapIgnoreTargetAttribute`, `MapConditionAttribute` and `MapConverterAttribute`.
- Attribute argument validation and read-only configuration properties.
