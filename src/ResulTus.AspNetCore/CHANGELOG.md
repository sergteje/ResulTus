# ResulTus.AspNetCore changelog

All notable changes to `ResulTus.AspNetCore` are documented in this file.

## [Unreleased]

## [1.14.0] - 2026-12-30

### Added

- Opt-in immutable `ResultHttpPolicy`, application and endpoint registrations, and contextual
  status selectors for the existing Minimal API and MVC converters. Exact code rules precede
  type rules; explicit per-call selectors and existing defaults remain intact.

- Opt-in client ProblemDetails localization using an explicit provider, per-call/endpoint/DI
  selection, request UI culture and safe fallback. Closed result filters and failure-only
  HTTP/MVC/validation adapters preserve the original machine-readable contract; server-detail
  redaction remains independent.

- Opt-in `ProducesResultErrors` documents explicitly selected catalog codes using the
  configured contextual status policy, with immutable per-status metadata and native/manual
  response precedence. Optional OpenAPI transformer example; no shipped OpenAPI dependency.

## [1.13.0] - 2026-12-26

### Added

- Opt-in `ProducesResult<T>()` and `ProducesResult()` Minimal API metadata for explicit
  success and ProblemDetails statuses, preserving existing native metadata and runtime conversion.

## [1.12.0] - 2026-12-26

### Added

- Add `PagedResponse<T>` and `CursorPageResponse<T>` DTOs for already-selected lists and
  explicit pagination metadata. No implicit enumeration, query, count or cursor generation.

## [1.11.1] - 2026-12-25

### Fixed

- Report missing validation details explicitly in both HTTP adapters.

## [1.11.0] - 2026-12-25

### Added

- Opt-in `WithProblemDetailsPolicy` for Minimal APIs and MVC: omit 5xx details while retaining the error code and ASP.NET Core correlation identifier (the current activity ID or request identifier); existing conversions remain unchanged.

## [1.10.0] - 2026-12-24

### Added

- Consumer-facing agent skill at `skills/resultus-aspnetcore/SKILL.md`, packed with the package for explicit installation via `dotnet-package-skills install`.

## [1.9.0] - 2026-12-23

### Added

- `validationSelector` overloads on `ToNoContentHttpResult`, `ToCreatedHttpResult` and
  `ToAcceptedHttpResult` (and the MVC `*ActionResult` equivalents), rendering the RFC 9457
  `errors` map on validation failures while keeping 204/201/202 on success.
- `Func<TSuccess, string>` `locationFactory` overloads on `ToCreatedHttpResult` and
  `ToCreatedActionResult`, including typed, validation-selector and status-selector combinations.
- `ToProblemHttpResult(this ValidationErrors)` and `ToProblemActionResult(this ValidationErrors)`.

## [1.8.0] - 2026-12-22

### Added

- Typed `Result<TSuccess, TError>` conversions to `IResult` and `ActionResult<TSuccess>` taking a
  `Func<TError, Error>` projector, with overloads for a custom `Func<Error, int>` status selector
  and a `Func<TError, ValidationErrors?>` validation selector that renders the RFC 9457 `errors`
  map on validation failures.
- Success-shape helpers for Minimal APIs and MVC: `ToNoContentHttpResult`/`ToNoContentActionResult`
  (`204`), `ToCreatedHttpResult`/`ToCreatedActionResult` (`201` with `Location`, value and typed
  projectors), `ToAcceptedHttpResult`/`ToAcceptedActionResult` (`202` with value), and
  `ToProblemHttpResult`/`ToProblemActionResult` for error branches, each with a custom status
  selector overload.
- Typed endpoint filter `ResultEndpointFilter<TSuccess, TError>` and
  `WithResultMapping<TSuccess, TError>(errorSelector)` for Minimal APIs.
