# ResulTus.Analyzers changelog

All notable changes to `ResulTus.Analyzers` are documented in this file.

## [Unreleased]

### Added

- RESULT010 identifies provably unread or immediately overwritten Result locals using conservative Roslyn data-flow analysis. Informational by default; existing diagnostic behavior and severities are unchanged.

## [1.9.1] - 2026-12-26

### Fixed

- RESULT001 and RESULT008 no longer report an ignored unit result when the official Testing success assertion has already checked its outcome. Nested payloads and unawaited assertions retain their diagnostics (#224).

## [1.9.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-analyzers/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.8.0] - 2026-12-23

### Added

- `RESULT009` (Warning): direct calls to the `ResulTus.Error` code factories are reported in
  consumer code so errors are declared through generated `[ResultErrors]` factories.
