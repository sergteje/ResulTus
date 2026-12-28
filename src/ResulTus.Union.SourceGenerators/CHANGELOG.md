# ResulTus.Union.SourceGenerators changelog

All notable changes to `ResulTus.Union.SourceGenerators` are documented in this file.

## [Unreleased]

## [0.4.0] - 2026-12-28

### Added

- Generate nested unions inside partial class, record and non-ref-like struct containers with preserved generic constraints, accessibility, escaped identifiers and collision-safe source paths.

## [0.3.0] - 2026-12-26

### Added

- Generate top-level generic partial unions with their declared constraints, arity-aware hint names and collision-safe Match result type parameters.

## [0.2.2] - 2026-12-25

### Fixed

- Escape keyword identifiers in generated union declarations and use safe source hint names. Report RESULTUNION002 for abstract unions and primary constructors (including positional records) before emitting source.

## [0.2.1] - 2026-12-25

### Fixed

- Report unsupported union containers and invalid variant types before emitting source.

## [0.2.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-union-source-generators/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [0.1.0] - 2026-12-21

### Added

- Incremental `UnionGenerator` that emits the closed discriminated union members for `[Union]`
  partial classes and records, without reflection.
- Compile-time diagnostics `RESULTUNION001`–`RESULTUNION004` for invalid shapes.
