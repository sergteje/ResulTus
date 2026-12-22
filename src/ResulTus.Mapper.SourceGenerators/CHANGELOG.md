# ResulTus.Mapper.SourceGenerators changelog

All notable changes to `ResulTus.Mapper.SourceGenerators` are documented in this file.

## [Unreleased]

## [0.1.0] - 2026-12-22

### Added

- Incremental `MapperGenerator` implementing `partial` mapping methods on `[Mapper]` classes.
- Convention mapping of objects, records, structs and inherited members; nested object helpers with
  cycle reuse; collection mapping; nullable handling and top-level null checks.
- Declarative configuration support for `[MapProperty]`, `[MapIgnoreSource]`, `[MapIgnoreTarget]`,
  `[MapCondition]` and `[MapConverter]`.
- Structural `Option<T>` and `Either<TLeft, TRight>` interoperability recognized by metadata name.
- Diagnostics `RESULTMAP001`–`RESULTMAP006` with analyzer release tracking.
