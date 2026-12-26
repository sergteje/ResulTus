# ResulTus.Union changelog

All notable changes to `ResulTus.Union` are documented in this file.

## [Unreleased]

## [0.3.0] - 2026-12-26

### Added

- Opt-in recognized-member duplicate and contradiction validation for Option, Either and Union JSON readers, with an independent unknown-member policy and source-generated metadata constructors.
- `Option.Zip` (pair or selector), lazy `OrElse` and `GetValueOrElse`, and active-side `Either.BiMap` / `Union.BiMap`.

## [0.2.1] - 2026-12-25

### Changed

- Document duplicate member handling and discarded Option payload semantics, preserving the existing JSON contract.

## [0.2.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-union/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [0.1.0] - 2026-12-21

### Added

- `Option<T>`, `Either<TLeft, TRight>` and `Union<T1, T2>` as `readonly record struct` values with
  `Match`, safe access, mapping, binding, value equality and hashing.
- `UnionResultExtensions` boundary conversions between the union types and `Result`/`Error`.
- Fixed-shape `System.Text.Json` converters for the three types, with an ambient factory and
  `JsonTypeInfo<T>` constructors for Native AOT.
- `UnionAttribute` consumed by `ResulTus.Union.SourceGenerators`.
