# ResulTus.HttpClient changelog

All notable changes to `ResulTus.HttpClient` are documented in this file.

## [Unreleased]

## [1.8.1] - 2026-12-25

### Fixed

- Treat duplicate ProblemDetails extension members as malformed JSON, returning a status error
  with the original HTTP status and parsing exception instead of leaking an `ArgumentException`.

## [1.8.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-httpclient/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

