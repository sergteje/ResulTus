# ResulTus.Union changelog

All notable changes to `ResulTus.Union` are documented in this file.

## [Unreleased]

## [0.1.0] - 2026-12-21

### Added

- `Option<T>`, `Either<TLeft, TRight>` and `Union<T1, T2>` as `readonly record struct` values with
  `Match`, safe access, mapping, binding, value equality and hashing.
- `UnionResultExtensions` boundary conversions between the union types and `Result`/`Error`.
- Fixed-shape `System.Text.Json` converters for the three types, with an ambient factory and
  `JsonTypeInfo<T>` constructors for Native AOT.
- `UnionAttribute` consumed by `ResulTus.Union.SourceGenerators`.
