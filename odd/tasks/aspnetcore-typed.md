# ResulTus.AspNetCore typed results, success shapes and typed filter

**Objective.** Extend `ResulTus.AspNetCore` with first-class conversions for
`Result<TSuccess, TError>` (a `Func<TError, Error>` projector, custom status selector and a
`ValidationErrors?` selector for validation-carrying errors), named success-shape helpers for
`204 No Content`, `201 Created` with `Location`, `202 Accepted` and ProblemDetails error branches
(for Minimal APIs and MVC), and a typed endpoint filter with an explicit error projector. This
lets Arquitectura delete its `BuildingBlocks.AspNetCore` conversion workarounds and map typed
errors without fabricating an untyped `Result`.
**Branch.** `feat/aspnetcore-typed`
**Delivery.** Additive API on the existing `ResulTus.AspNetCore` package (independent SemVer;
release preparation keeps `<Version>`/baseline handling for the owner). No new dependency, no new
package; push/PR/merge/release stay with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.AspNetCore.Tests/ResulTus.AspNetCore.Tests.csproj -c Release`).

## Specs

**S1 - Compatibility and package.** `ResulTus.AspNetCore` keeps targeting
`net8.0;net9.0;net10.0;net11.0` with trimming/AOT enabled and the same references (`ResulTus`,
`ResulTus.Validation`, `Microsoft.AspNetCore.App`). All existing `Result`, `Result<T>` and
`Result<T, ValidationErrors>` conversions, selectors and endpoint filters keep their signatures and
behavior. The new surface is additive and XML-documented.

**S2 - Typed conversions.** `ResultHttpResultExtensions` exposes for
`Result<TSuccess, TError>`:
- `ToHttpResult<TSuccess, TError>(Func<TError, Error> errorSelector)`;
- `ToHttpResult<TSuccess, TError>(Func<TError, Error> errorSelector, Func<Error, int> statusSelector)`;
- `ToHttpResult<TSuccess, TError>(Func<TError, Error> errorSelector, Func<TError, ValidationErrors?> validationSelector)`;
- `ToHttpResult<TSuccess, TError>(Func<TError, Error> errorSelector, Func<TError, ValidationErrors?> validationSelector, Func<Error, int> statusSelector)`.

`ResultActionResultExtensions` exposes the same four overloads as
`ToActionResult<TSuccess, TError>(...)` returning `ActionResult<TSuccess>`. Every selector is
validated as non-`null` up front (`ArgumentNullException`) before inspecting the result. On success
the result becomes `200 OK` with the value (`Results.Ok(value)` / `ActionResult<TSuccess>` carrying
the value) and no selector is invoked. On failure: when a `validationSelector` is supplied it is
invoked first; a non-`null` `ValidationErrors` renders the existing validation problem document
(`status` `400`, `errors` map) and neither `errorSelector` nor `statusSelector` runs; a `null`
result (or no validation selector) invokes `errorSelector` once and renders the ProblemDetails
document for the projected `Error`, with the status from `statusSelector(projectedError)` or
`ResultHttpStatus.GetStatusCode(projectedError)` when no status selector is supplied. Each
selector runs at most once per conversion.

**S3 - Minimal API success shapes.** `ResultHttpResultExtensions` exposes, each with a default
status-mapping overload and a trailing `Func<Error, int> statusSelector` overload where a failure
is possible:
- `ToNoContentHttpResult(this Result result)` — `204 No Content` with an empty body on success;
- `ToCreatedHttpResult<T>(this Result<T> result, string location)` and
  `ToCreatedHttpResult<TSuccess, TError>(this Result<TSuccess, TError> result, string location,
  Func<TError, Error> errorSelector)` — `201 Created` with the `Location` header set to `location`
  and the success value as JSON body;
- `ToAcceptedHttpResult<T>(this Result<T> result)` and
  `ToAcceptedHttpResult<TSuccess, TError>(this Result<TSuccess, TError> result,
  Func<TError, Error> errorSelector)` — `202 Accepted` carrying the success value as JSON body;
- `ToProblemHttpResult(this Error error)` — the same RFC 9457 `ProblemDetails` `IResult` the
  conversion produces for a failure, with the default mapping or a supplied `statusSelector`.

On success the value is untouched and no selector runs; a `null` `location` throws
`ArgumentNullException` before anything else. On failure the shape helpers return the same mapped
ProblemDetails as S2 (typed overloads project through `errorSelector`; no validation selector on
the success-shape helpers). `ToProblemHttpResult` never throws for an undefined `ErrorType`
because the mapping is total.

**S4 - MVC success shapes.** `ResultActionResultExtensions` exposes the MVC equivalents:
- `ToNoContentActionResult(this Result result)` — `NoContentResult` on success;
- `ToCreatedActionResult<T>(this Result<T> result, string location)` and
  `ToCreatedActionResult<TSuccess, TError>(this Result<TSuccess, TError> result, string location,
  Func<TError, Error> errorSelector)` — `ActionResult<T>` whose success result is
  `CreatedResult(location, value)`;
- `ToAcceptedActionResult<T>(this Result<T> result)` and
  `ToAcceptedActionResult<TSuccess, TError>(this Result<TSuccess, TError> result,
  Func<TError, Error> errorSelector)` — `ActionResult<T>` whose success result is
  `AcceptedResult` carrying the value with no `Location`;
- `ToProblemActionResult(this Error error)` — the `IActionResult` `ObjectResult` carrying the
  ProblemDetails document with the default mapping.

Each has the same default and trailing `Func<Error, int> statusSelector` overloads, the same
failure mapping and the same up-front validation rules as S3.

**S5 - Typed endpoint filter.** `ResultEndpointFilter<TSuccess, TError>` is a public sealed
`IEndpointFilter` constructed with a non-`null` `Func<TError, Error> errorSelector`; it converts a
`Result<TSuccess, TError>` returned by the next filter or handler into the result of
`ToHttpResult(errorSelector)` (default status mapping) and returns every other value untouched.
`ResultEndpointFilterExtensions.WithResultMapping<TSuccess, TError>(this RouteHandlerBuilder
builder, Func<TError, Error> errorSelector)` registers it, validating both arguments. The existing
filters and extension XML documentation no longer claim the typed tier is outside the filter
surface: they point to the typed overload with an explicit projector while keeping the note that
the `ValidationErrors` bridge remains the explicit conversion route.

**S6 - Verification.** Tests cover every new method through public behavior: typed success without
selector invocation, typed failure through the default and custom status mapping, validation
selector non-`null` (`400` plus `errors` map) and `null` (fallback to `errorSelector`), each
selector invoked at most once, null-selector and null-location validation, `204` empty body, `201`
with `Location` header and value body, `202` with value body, `ProblemDetails` error branches,
MVC result types (`NoContentResult`, `CreatedResult`, `AcceptedResult`, `ObjectResult`) and
statuses, and the typed filter converting its own closed type while passing other values through
untouched. Existing tests keep passing. The package stays at or above the 90% coverage gate;
Release build, full solution tests, ApiCompat snapshot, SnippetGate and DocFX stay green.

**S7 - Documentation.** `src/ResulTus.AspNetCore/README.md` documents the typed conversions
(error, validation and status selectors), the HTTP and MVC success shapes and the typed endpoint
filter with compiled snippets; `src/ResulTus.AspNetCore/CHANGELOG.md` and the root `CHANGELOG.md`
record the additive change under `[Unreleased]`.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3, S4, S5 | inline | done | c7d3a42 |
| T2 | S6 | inline | done | c7d3a42 |
| T3 | S6, S7 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-22).** "Adelante" — continue the Arquitectura adoption sequence with
`ResulTus.AspNetCore` after `ResulTus.Diagnostics` 1.8.0 was published: typed-result conversions
and success shapes (`204`, `201` with `Location`, `202`).

**L2 - RED/GREEN and verification evidence (2026-12-22).** Test-first: the new typed conversion,
success-shape and typed-filter tests were written first and failed RED as missing-API compile
errors (CS1061/CS1501/CS1929/CS0305); the implementation made the focused suite GREEN 91/91 on
net8/9/10/11. Release build 0 warnings/0 errors; full solution tests green (exit 0); ApiCompat
snapshot regenerated with the 36 new `ResulTus.AspNetCore` surface lines; `ResulTus.AspNetCore`
coverage 99.46% lines (0.9946 line-rate, 0.9838 branch-rate, gate >=90%); SnippetGate 42
documents/224 blocks; DocFX 0 warnings/0 errors. The success-shape helpers use the same names
Arquitectura's `BuildingBlocks.AspNetCore` workarounds used (`ToNoContentHttpResult`,
`ToCreatedHttpResult`, `ToAcceptedHttpResult`, `ToProblemHttpResult`) plus MVC equivalents so the
workarounds can be deleted; the typed filter was added as part of the typed surface.

**L3 - Release preparation (2026-12-22).** Owner approved publishing the new package. `ResulTus.AspNetCore`
moves to `<Version>1.8.0</Version>` with baseline `1.7.0` and the package changelog section
`[1.8.0] - 2026-12-22`; local `dotnet pack` produced the `1.8.0` nupkg/snupkg; release tag
`ResulTus.AspNetCore-v1.8.0`.
