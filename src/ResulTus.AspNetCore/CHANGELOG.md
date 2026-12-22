# ResulTus.AspNetCore changelog

All notable changes to `ResulTus.AspNetCore` are documented in this file.

## [Unreleased]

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
