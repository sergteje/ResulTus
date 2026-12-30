# ResulTus.Validation changelog

All notable changes to `ResulTus.Validation` are documented in this file.

## [Unreleased]

## [1.10.0] - 2026-12-30

### Added

- Informational severity and explicit projection from completed validation results into ordered opt-in reports.

## [1.9.0] - 2026-12-26

### Added

- Opt-in `ValidationReport` and severity-bearing incidents for retaining warnings alongside errors, querying nested field paths, and explicitly projecting errors into the unchanged `ValidationErrors` contract.

- Opt-in `ValidateAnnotationProperties` for explicitly selected DataAnnotations property attributes with deterministic ordering, strict selection validation, and unchanged whole-object behavior.

## [1.8.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-validation/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

