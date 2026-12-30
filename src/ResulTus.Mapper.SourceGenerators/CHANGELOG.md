# ResulTus.Mapper.SourceGenerators changelog

All notable changes to `ResulTus.Mapper.SourceGenerators` are documented in this file.

## [Unreleased]

## [1.5.0] - 2026-12-30

### Added

- Generate exhaustive explicit variant-to-variant mappings for generated Union wrappers, including matching fallible Result branches; keep the Mapper runtime dependency graph unchanged.

- Inline acyclic conventional nested reference DTO construction in structural query projections, preserving null/condition defaults and diagnosing recursive pairs without runtime helpers or query execution.

## [1.4.0] - 2026-12-28

### Added

- Generate opt-in fallible constructor/member creation mappings with explicit and non-nullable flattened paths, preserving the first compatible Result error before destination construction.

## [1.3.0] - 2026-12-26

### Added

- Opt-in strict readable root source coverage via `[MapStrictSource(true)]`, with method-level override.
- Opt-in strict writable target coverage via `[MapStrictTarget(true)]`, with method-level override.

## [1.2.0] - 2026-12-26

### Added

- Opt-in parameterless `Expression<Func<TSource, TTarget>>` projection methods for structural
  scalar mapping, target construction, flattening, ignores and conditions; unsupported projection
  conversions report `RESULTMAP008`. No provider-specific behavior is assumed.
- Generate two-parameter void mapping methods that update existing target classes without constructing a new root, including conditional and skip-null assignment.

## [1.1.2] - 2026-12-25

### Fixed

- Preserve object identity for recursive generated mapping pairs that can publish their target
  before recursive assignment; reject cycles through unfinished construction/configured roots with
  a controlled exception instead of unbounded recursion.
- Use only array and collection-interface counts for collection capacities, and grow or trim
  generated arrays to the actual enumeration length.

### Documentation

- Define last-enumerated-value behavior when converted dictionary keys collide.

## [1.1.1] - 2026-12-25

### Fixed

- Preserve reserved identifiers in generated partial mapper declarations.

## [1.1.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-mapper-source-generators/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.0.0] - 2026-12-23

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
- Public instance fields participate as source and target members alongside properties, including
  flattening, explicit paths, conditions and inheritance; `init`/`required` targets are set in the
  object initializer.
- Nullable reference top-level source parameters with nullable target return types return `default`
  (`null`) for a null source while non-nullable targets keep `ArgumentNullException`.
- Built-in `enum` → `string` (`ToString`, nullable `?.ToString`) and `string` → `enum`
  (`Enum.Parse<TEnum>`, nullable string guarding `null` to `default`) conversions, including
  collection/dictionary elements.
- Measured `MapperBenchmark` rows against Mapster 10.0.16 and hand-written mapping, recorded in
  `docs/performance.md` (two confirmed runs).

## [0.1.0] - 2026-12-22

### Added

- Incremental `MapperGenerator` implementing `partial` mapping methods on `[Mapper]` classes.
- Convention mapping of objects, records, structs and inherited members; nested object helpers with
  cycle reuse; collection mapping; nullable handling and top-level null checks.
- Declarative configuration support for `[MapProperty]`, `[MapIgnoreSource]`, `[MapIgnoreTarget]`,
  `[MapCondition]` and `[MapConverter]`.
- Structural `Option<T>` and `Either<TLeft, TRight>` interoperability recognized by metadata name.
- Diagnostics `RESULTMAP001`–`RESULTMAP006` with analyzer release tracking.
