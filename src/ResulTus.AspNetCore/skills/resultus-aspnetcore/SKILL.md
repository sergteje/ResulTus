---
name: resultus-aspnetcore
description: "Trigger: ResulTus.AspNetCore, ToActionResult, ToHttpResult, ProblemDetails, ASP.NET Core result response. Map ResulTus results to HTTP."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when an ASP.NET Core controller action or Minimal API endpoint must return a `Result`, `Result<T>` or `Result<TSuccess, TError>` as an HTTP response with RFC 9457 `ProblemDetails`.

## Hard Rules

- Use `ToActionResult` for MVC (`IActionResult`/`ActionResult<T>`) and `ToHttpResult` for Minimal APIs (`IResult`); do not mix response types in one action.
- Default status mapping: Validation 400, Unauthorized 401, Forbidden 403, NotFound 404, Conflict 409, Cancelled 499, Timeout 504, Failure/Unexpected/None 500.
- A custom `Func<Error, int>` selector always wins; selectors receive the whole error including code and message. Opt-in `ResultHttpPolicy` provides immutable code-before-type rules, with contextual precedence per-call > endpoint > application > default. Register through `AddResultHttpPolicy` / `WithResultHttpPolicy`; `WithResultMapping` automatically uses contextual mapping for failures. Direct adapters remain unchanged unless passed `HttpContext.GetResultStatusSelector()`; structured validation still returns the 400 errors map. Status mapping does not enable redaction, so compose the production ProblemDetails policy separately.
- Typed `Result<TSuccess, TError>` requires an explicit `Func<TError, Error>` projector; add a `Func<TError, ValidationErrors?>` selector to return a 400 with the `errors` map when validation errors are present.
- `ProblemDetails` leaves `type` unset (RFC 9457 `about:blank`), includes `code` as an extension and omits `detail` when the error has no message.
- For production responses, apply `WithProblemDetailsPolicy(HttpContext)` after conversion, or register `WithProblemDetailsPolicy()` before `WithResultMapping()` on a route. It removes 5xx details, preserves codes, adds `traceId` using `Activity.Current?.Id ?? HttpContext.TraceIdentifier`, and leaves 4xx responses unchanged. Existing conversions are unchanged unless you opt in; use `includeServerErrorDetails: true` only for trusted diagnostics.
- Opt in to client problem localization with `IResultProblemDetailsLocalizer` registered through normal DI, `WithResultProblemDetailsLocalizer` endpoint conventions, or an explicit provider in `ToLocalizedProblemHttpResult` / `ToLocalizedProblemActionResult`. Localizer precedence is per-call > endpoint > DI, independent of status selection; the closed result filters localize failures only. Provide safe text by code/type/final 4xx status and request UI culture, never raw messages; absent translation omits ordinary detail, validation issue code projection preserves paths and messages on fallback. No 5xx translation, no global culture changes; retain explicit production redaction.
- Use `ProducesResult<T>(successStatusCode, problemStatusCodes...)` or bodyless `ProducesResult(...)` to opt in to explicit Minimal API response metadata. Existing status metadata wins; compose native `ProducesValidationProblem()` for the 400 errors map. Metadata never changes runtime conversion.
- Use `ProducesResultErrors` with explicitly selected `(Code, Type)` catalog pairs when the contextual status policy applies. Existing response declarations win; unknown runtime codes are not inferred. An optional application OpenAPI transformer may expose `ResultErrorResponseMetadata` as `x-result-error-codes`, never as an exhaustive enum or with raw details/templates.
- Success-shape helpers: `ToNoContentHttpResult`/`ToNoContentActionResult`, `ToCreatedHttpResult(location)`/`ToCreatedActionResult(location)`, `ToAcceptedHttpResult`/`ToAcceptedActionResult`.
- On .NET 10+ `ActionResult<T>` converts through MVC; use unit `Result` conversions when you need `IActionResult` directly.

- Use `PagedResponse<T>(items, page, size, total)` for one-based offset pagination and
  `CursorPageResponse<T>(items, size, nextCursor)` for cursor pagination; positive size/page,
  nullable nonnegative total (unknown when null), null next cursor (terminal page).
  These DTOs retain an already-selected `IReadOnlyList<T>` and never query, enumerate,
  count or copy it. Do not generate cursors or guess totals. Wrap the DTO in the existing result
  tier if needed; register the closed type in source-generated JSON metadata for AOT-safe paths.

## Decision Gates

| Context | Conversion |
| --- | --- |
| Minimal API | `result.ToHttpResult()` or custom selector / typed projector |
| MVC controller | `result.ToActionResult()` |
| Typed result with custom error | `ToHttpResult(error => error.ToError(), optional statusSelector, optional validationSelector)` |
| Typed result with validation detail | Pass a selector `error => error.Errors` |
| Custom status by code | Pass `Func<Error, int>` or a contextual selector from `GetResultStatusSelector()` |
| No-content/created/accepted success | Use the named success-shape helpers |
| Pagination success | Wrap already-selected items in `PagedResponse<T>` or `CursorPageResponse<T>`; convert the existing result |

## Execution Steps

1. Choose HTTP vs MVC conversion family and the result tier.
2. For typed results supply `errorSelector`; optionally supply status and validation selectors.
3. For custom code-based statuses add the status selector.
4. Return directly from the handler/action; do not manually construct `ObjectResult`/`Results.Problem`.
5. Check that validation selectors return `ValidationErrors` only when the response should be 400.

## Output Contract

Return the endpoint or action returning the correct `IResult`/`ActionResult` type, with explicit selectors where defaults do not fit and ProblemDetails preserved.

## References

No additional local files; this skill is self-contained.
