# ResulTus.HttpClient changelog

All notable changes to `ResulTus.HttpClient` are documented in this file.

## [Unreleased]

## [1.10.0] - 2026-12-26

### Added

- Bounded success-body downloads into caller-owned writable streams with explicit byte limits, existing HTTP failure classification and no retries.

## [1.9.2] - 2026-12-25

### Fixed

- Make structural ProblemDetails equality and hashing agree for reordered and nested JSON, including
  equivalent numeric representations on frameworks that compare them mathematically.
- Reject malformed Unicode throughout nested ProblemDetails extension names and strings, preserving
  the actual HTTP status and JSON parsing exception.

## [1.9.1] - 2026-12-25

### Fixed

- Preserve HTTP status and JSON parsing errors on malformed Unicode in ProblemDetails names or values.

## [1.9.0] - 2026-12-25

### Added

- Per-call ProblemDetails byte budgets for raw and typed response conversions and typed HTTP sends,
  retaining all existing signatures.

### Fixed

- Reject duplicate decoded standard ProblemDetails members by the same ordinal, case-sensitive rule
  as extensions, retaining the actual HTTP status and parsing exception without exposing ambiguous data.
- Cap problem JSON at 1 MiB by default, reject overflow before copying into the parsing buffer, and
  avoid full send-time buffering for typed sends while retaining caller cancellation, timeout, transport
  classification, the client's existing buffer cap and response ownership.

## [1.8.1] - 2026-12-25

### Fixed

- Treat duplicate ProblemDetails extension members as malformed JSON, returning a status error
  with the original HTTP status and parsing exception instead of leaking an `ArgumentException`.

## [1.8.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-httpclient/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

