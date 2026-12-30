# ResulTus.Collections changelog

All notable changes to `ResulTus.Collections` are documented in this file.

## [Unreleased]

## [1.11.0] - 2026-12-30

### Added

- Opt-in typed and value-tier bounded parallel fail-fast traversal with deterministic lowest-index failure selection, cooperative stop and complete drain.

## [1.10.0] - 2026-12-26

### Added

- Incremental read-only async batches and collecting batch reports with global offsets, bounded processing and no prefetch of the next batch.

- Opt-in bounded parallel collecting traversal for typed and value-tier async streams, preserving source indexes while draining all started work on failure or cancellation.

## [1.9.0] - 2026-12-26

### Added

- Typed `Partition`, `TryFirstFailure` and `AllSucceeded` for enumerable, array and read-only list sources, preserving null domain errors.
- Opt-in sequential collecting traversal with a read-only, indexed report for value and typed result selectors, including async streams.

## [1.8.1] - 2026-12-25

### Fixed

- Observe cancellation after task completion, selectors and the final enumeration/disposal boundary, including short-circuit failures.

## [1.8.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-collections/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

