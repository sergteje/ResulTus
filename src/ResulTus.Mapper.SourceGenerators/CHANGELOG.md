# ResulTus.Mapper.SourceGenerators changelog

All notable changes to `ResulTus.Mapper.SourceGenerators` are documented in this file.

## [Unreleased]

### Added

- Convention flattening of nested source properties up to four segments for target properties and
  constructor parameters, with exact-name precedence, null-conditional access for nullable
  intermediates and single-evaluation value extraction.
- Dotted source paths in `[MapProperty]` (for example `Customer.Address.City`).
- `RESULTMAP007` diagnostic for ambiguous flattened source paths; explicit dotted paths resolve the
  ambiguity.
- Dictionary mapping for `Dictionary`, `IDictionary` and `IReadOnlyDictionary` targets from
  dictionary or `KeyValuePair` sequence sources, with key/value conversion through the existing
  pipeline.
- Set targets `HashSet<T>`, `ISet<T>` and `IReadOnlySet<T>`; collection and dictionary
  generation now uses loop helpers with pre-sized capacity instead of LINQ/delegates.

## [0.1.0] - 2026-12-22

### Added

- Incremental `MapperGenerator` implementing `partial` mapping methods on `[Mapper]` classes.
- Convention mapping of objects, records, structs and inherited members; nested object helpers with
  cycle reuse; collection mapping; nullable handling and top-level null checks.
- Declarative configuration support for `[MapProperty]`, `[MapIgnoreSource]`, `[MapIgnoreTarget]`,
  `[MapCondition]` and `[MapConverter]`.
- Structural `Option<T>` and `Either<TLeft, TRight>` interoperability recognized by metadata name.
- Diagnostics `RESULTMAP001`–`RESULTMAP006` with analyzer release tracking.
