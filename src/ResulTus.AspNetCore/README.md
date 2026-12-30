# ResulTus.AspNetCore — results as ASP.NET Core responses

[![NuGet](https://img.shields.io/nuget/v/ResulTus.AspNetCore?label=nuget)](https://www.nuget.org/packages/ResulTus.AspNetCore)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.AspNetCore?label=downloads)](https://www.nuget.org/packages/ResulTus.AspNetCore)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-dark.png">
  <img src="https://raw.githubusercontent.com/sergteje/ResulTus/main/assets/branding/logo-light.png" alt="ResulTus - Make every result count." width="420">
</picture>

This package turns a [ResulTus](https://github.com/sergteje/ResulTus) `Result`, `Result<T>` or typed
`Result<TSuccess, TError>` into an ASP.NET Core response. A success becomes `200 OK` carrying the
value; a failure becomes a mapped status code carrying an RFC 9457 ProblemDetails document that
describes the `Error`. MVC controllers use `ToActionResult`, Minimal APIs use `ToHttpResult` or the
`WithResultMapping()` endpoint filter, typed results project their error through
`Func<TError, Error>`, the named success-shape helpers cover `204`, `201` with `Location` and `202`,
and a validation result renders its field errors as the `errors` member RFC 9457 defines.

## Install

```bash
dotnet add package ResulTus.AspNetCore
```

## Pagination responses

Wrap items that the application has already selected. Offset and cursor pagination
are separate, additive response shapes, so cursor and offset metadata cannot be mixed.

```csharp
using ResulTus;
using ResulTus.AspNetCore;

// Existing materialized items: no query or count is performed by either DTO.
int[] items = [10, 20];
var page = new PagedResponse<int>(items, page: 1, size: 2, total: 5);
var http = Result<PagedResponse<int>>.Success(page).ToHttpResult();
var mvc = Result<PagedResponse<int>>.Success(page).ToActionResult();

var unknown = new PagedResponse<int>(items, page: 2, size: 2);
var cursor = new CursorPageResponse<int>(items, size: 2, nextCursor: "opaque-token");
var terminal = new CursorPageResponse<int>([], size: 2);
```

- Offset pagination: one-based `Page`, positive `Size`, and a nullable nonnegative
  `long Total`. Null means unknown; zero is a known empty total. Empty items are valid,
  including an out-of-range page. No page-count/offset arithmetic is performed.
- Cursor pagination: positive `Size`, opaque `NextCursor`, and no offset or total.
  Null means there is no next page. Non-blank tokens are preserved exactly, not interpreted.
- Both expose `IReadOnlyList<T> Items` and retain the supplied reference without reading
  its count, enumerating or copying it. The caller owns consistency (including number of
  returned items and metadata), lifetime and mutation. Do not mutate it during serialization.
- Invalid arguments are rejected with argument exceptions. These DTOs describe a
  successful response; use ordinary result validation for invalid incoming requests.
- Existing Result conversions apply without a new adapter, preserving failure behavior.
  Default JSON naming/null rules remain the application's configuration. For source-generated
  JSON, register each closed DTO type in the application's `JsonSerializerContext` and use
  its `JsonTypeInfo<T>` in the application's AOT-safe JSON response path.

## Dependencies

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
  types the conversions extend.
- [`ResulTus.Validation`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Validation/README.md)
  — supplies `ValidationErrors` and `ValidationIssue` for the validation conversions.
- The ASP.NET Core shared framework (`Microsoft.AspNetCore.App`): the package multi-targets
  `net8.0`, `net9.0`, `net10.0` and `net11.0` and adds no third-party dependency.

## What you get

Conversion families for the unit, generic and typed tiers, each with a default status mapping and
custom-selector overloads:

| Source | Method | Returns |
| --- | --- | --- |
| `Result` | `ToActionResult()` | `IActionResult` — `OkResult`, or an `ObjectResult` carrying ProblemDetails |
| `Result` | `ToActionResult(statusSelector)` | Same, with your `Func<Error, int>` choosing the status |
| `Result<T>` | `ToActionResult()` | `ActionResult<T>` carrying the value, or ProblemDetails |
| `Result<T>` | `ToActionResult(statusSelector)` | Same, with your selector |
| `Result<TSuccess, TError>` | `ToActionResult(errorSelector[, statusSelector])` | `ActionResult<TSuccess>`, or ProblemDetails from the projected error |
| `Result` | `ToHttpResult()` | `IResult` — `Results.Ok()`, or a problem result |
| `Result` | `ToHttpResult(statusSelector)` | Same, with your selector |
| `Result<T>` | `ToHttpResult()` | `IResult` carrying the value, or a problem result |
| `Result<T>` | `ToHttpResult(statusSelector)` | Same, with your selector |
| `Result<TSuccess, TError>` | `ToHttpResult(errorSelector[, statusSelector])` | `IResult`, or a problem result from the projected error |

The typed conversions also accept a `Func<TError, ValidationErrors?>` validation selector. The
named success-shape helpers cover `204 No Content`, `201 Created` with a `Location` header, `202
Accepted` and ProblemDetails error branches, for both Minimal APIs and MVC; see
[Success shapes](#success-shapes).

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using ResulTus;
using ResulTus.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/products/{id:int}", (int id) =>
{
    Result<string> product = id == 0
        ? Result<string>.Failure(Error.NotFound("PRODUCT_NOT_FOUND", "No product with that id"))
        : Result<string>.Success($"product {id}");

    return product.ToHttpResult();
});

app.Run();
```

The same result inside a controller:

```csharp
using Microsoft.AspNetCore.Mvc;
using ResulTus;
using ResulTus.AspNetCore;

[ApiController]
[Route("products")]
public sealed class ProductsController : ControllerBase
{
    [HttpGet("{id:int}")]
    public ActionResult<string> Get(int id) =>
        (id == 0
            ? Result<string>.Failure(Error.NotFound("PRODUCT_NOT_FOUND"))
            : Result<string>.Success($"product {id}"))
        .ToActionResult();
}
```

A selector receives the whole `Error`, so it can map on the code as well as the type, and it always
wins over the default mapping:

```csharp
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ResulTus;
using ResulTus.AspNetCore;

Result<int> conflict = Result<int>.Failure(Error.Conflict("ALREADY_EXISTS"));

ActionResult<int> mapped = conflict.ToActionResult(_ => 422);
IResult minimal = conflict.ToHttpResult(_ => 422);
```

On .NET 10 and later, `ActionResult<T>` implements `IConvertToActionResult` instead of
`IActionResult` directly. Return it from the action and MVC converts it — the controller example
above does exactly that. When you need an `IActionResult` in hand, the unit-tier
`Result.ToActionResult` overloads return it directly.

## Application and endpoint status policies

Register a `ResultHttpPolicy` only when an application needs a shared error-status convention.
Each policy copies its source rules and matches an exact, case-sensitive error code before its
error type. Duplicate keys, blank codes, undefined error categories (including `None`) and
statuses outside 400–599 are rejected at construction. An absent rule is not an error: the
selector continues to the next level.

The contextual precedence is **per-call selector > endpoint policy > application policy >
existing default**. In each policy level, code wins over type. Register at most one global
policy per application with `AddResultHttpPolicy`; attach an endpoint policy with
`WithResultHttpPolicy` (including endpoint group or MVC registration conventions). ASP.NET Core's
last policy metadata entry is the endpoint policy; multiple metadata entries are not merged.

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddResultHttpPolicy(new ResultHttpPolicy(
    codeStatuses: [new("CONFLICT", 409)],
    typeStatuses: [new(ErrorType.NotFound, 404)]));
var app = builder.Build();

app.MapGet("/policy-example", () => Result.Failure(Error.Conflict("CONFLICT")))
    .WithResultHttpPolicy(new ResultHttpPolicy(codeStatuses: [new("CONFLICT", 422)]))
    .WithProblemDetailsPolicy()
    .WithResultMapping();
```

For direct Minimal API or MVC conversions, use the contextual selector in an existing
`statusSelector` overload; for example, inside a controller:

```csharp
using Microsoft.AspNetCore.Mvc;
using ResulTus;
using ResulTus.AspNetCore;

public sealed class PolicyProductsController : ControllerBase
{
    public IActionResult Get() => Result.Failure(Error.NotFound("PRODUCT_MISSING"))
        .ToActionResult(HttpContext.GetResultStatusSelector())
        .WithProblemDetailsPolicy(HttpContext);
}
```

Existing direct parameterless adapters still use their original default, even with DI configured;
an existing explicit selector always owns the per-call status. Contextual mapping in
`WithResultMapping` affects only converted failures, not successes or unmatched result tiers.
The structured validation-selector bridge is unchanged and retains its 400 errors map.

Status mapping alone does not redact details or add public error state. For production
responses, compose the existing `WithProblemDetailsPolicy` **after** explicit conversion or
**before** `WithResultMapping()` on a Minimal API route, as above. It redacts details according to
the final HTTP status and adds a trace identifier for 5xx responses; use public, non-secret error
codes. This policy does not infer OpenAPI response metadata; continue declaring it explicitly.

## Typed results

`Result<TSuccess, TError>` converts through an explicit `Func<TError, Error>` projector, so the
error type keeps its own shape and the projector decides how it maps to the RFC 9457
`ProblemDetails`. On success the projector is never invoked; on failure it runs once and supplies
the `code`, `detail` and default status mapping.

```csharp
using ResulTus;
using ResulTus.Validation;

public sealed record OrderError(string Code, string? Message, ValidationErrors? Errors = null);

public static class OrderErrorMapping
{
    public static Error ToError(this OrderError error) => Error.NotFound(error.Code, error.Message);
}
```

The typed overloads also take a `Func<Error, int>` status selector and a
`Func<TError, ValidationErrors?>` validation selector. When the validation selector returns a
`ValidationErrors` value, the response is `400 Bad Request` with the RFC 9457 `errors` map; when it
returns `null`, the conversion falls back to `errorSelector` and the status mapping:

```csharp
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ResulTus;
using ResulTus.AspNetCore;
using ResulTus.Validation;

Result<int, OrderError> order = Result<int, OrderError>.Success(42);
IResult ok = order.ToHttpResult(error => error.ToError());
IResult conflict = Result<int, OrderError>.Failure(new OrderError("duplicate", "already exists"))
    .ToHttpResult(error => error.ToError(), _ => 409);

Result<int, OrderError> invalid = Result<int, OrderError>.Failure(
    new OrderError("invalid", null, new ValidationErrors([new ValidationIssue("Name", "required")])));
IResult validationProblem = invalid.ToHttpResult(error => error.ToError(), error => error.Errors);

ActionResult<int> actionOk = order.ToActionResult(error => error.ToError());
ActionResult<int> actionConflict = Result<int, OrderError>.Failure(new OrderError("duplicate", "already exists"))
    .ToActionResult(error => error.ToError(), _ => 409);
ActionResult<int> actionValidation = invalid.ToActionResult(error => error.ToError(), error => error.Errors);
```

## Minimal API filters

A Minimal API handler that returns a `Result` or a `Result<T>` can be converted without calling
`ToHttpResult()` in every handler. `WithResultMapping()` and `WithResultMapping<T>()` add an
`IEndpointFilter` to the route; it converts the handler's own result and leaves every other return
value untouched:

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using ResulTus;
using ResulTus.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/health", () => Result.Success())
    .WithResultMapping();

app.MapGet("/products/{id:int}", (int id) =>
{
    return id == 0
        ? Result<string>.Failure(Error.NotFound("PRODUCT_NOT_FOUND", "No product with that id"))
        : Result<string>.Success($"product {id}");
})
.WithResultMapping<string>();

app.Run();
```

The registration is closed at compile time, one overload per tier: `WithResultMapping()` handles
`Result`, `WithResultMapping<T>()` handles `Result<T>` and
`WithResultMapping<TSuccess, TError>(errorSelector)` handles `Result<TSuccess, TError>`. A filter
receives the handler's return value as `object`, so recognizing the type at run time would need
reflection, and this package is AOT-compatible and trimming-safe; pick the overload that matches
what the handler returns.

Only the handler's own tier is converted. An `IResult`, a DTO, a string or `null` comes back
untouched, and so does a result over a different success or error type, so adding the filter never
changes a handler that returns something else. The failure path uses the contextual endpoint,
global and default status mapping described below; without an opt-in policy it matches the
parameterless `ToHttpResult()`. For a per-call selector or the validation bridge, call the
conversion itself.

The typed registration takes the explicit error projector, because the error type is the policy
that decides the status:

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using ResulTus;
using ResulTus.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/orders/{id:int}", (int id) =>
{
    return id == 0
        ? Result<int, OrderError>.Failure(new OrderError("ORDER_NOT_FOUND", "No order with that id"))
        : Result<int, OrderError>.Success(id);
})
.WithResultMapping<int, OrderError>(error => error.ToError());

app.Run();
```

The `Result<TSuccess, ValidationErrors>` validation bridge remains its own explicit
`ToHttpResult()` and `ToActionResult()` conversion.

## Success shapes

The default success is `200 OK`. Named helpers cover the other REST success shapes for both
Minimal APIs and MVC, with the same failure mapping, typed projectors and optional
`Func<Error, int>` status selector:

| Shape | Minimal API | MVC |
| --- | --- | --- |
| `204 No Content` | `ToNoContentHttpResult()` | `ToNoContentActionResult()` |
| `201 Created` + `Location` | `ToCreatedHttpResult(location)` | `ToCreatedActionResult(location)` |
| `202 Accepted` | `ToAcceptedHttpResult()` | `ToAcceptedActionResult()` |
| Error branch | `error.ToProblemHttpResult()` | `error.ToProblemActionResult()` |

```csharp
using Microsoft.AspNetCore.Http;
using ResulTus;
using ResulTus.AspNetCore;

IResult noContent = Result.Success().ToNoContentHttpResult();
IResult created = Result<int>.Success(7).ToCreatedHttpResult("/orders/7");
IResult accepted = Result<string>.Success("job-1").ToAcceptedHttpResult();
IResult conflict = Error.Conflict("DUPLICATE").ToProblemHttpResult();

Result<int, OrderError> typedOrder = Result<int, OrderError>.Success(7);
IResult typedCreated = typedOrder.ToCreatedHttpResult("/orders/7", error => error.ToError());
IResult typedAccepted = typedOrder.ToAcceptedHttpResult(error => error.ToError());
```

```csharp
using Microsoft.AspNetCore.Mvc;
using ResulTus;
using ResulTus.AspNetCore;

IActionResult noContent = Result.Success().ToNoContentActionResult();
ActionResult<int> created = Result<int>.Success(7).ToCreatedActionResult("/orders/7");
ActionResult<string> accepted = Result<string>.Success("job-1").ToAcceptedActionResult();
IActionResult conflict = Error.Conflict("DUPLICATE").ToProblemActionResult();
```

On success the value is untouched and `location` becomes the `Location` header on `201`; `202`
carries the value with no `Location`; `204` has an empty body. On failure every helper renders the
same ProblemDetails response as the base conversion, and a `null` `location` or selector throws
`ArgumentNullException` before anything is mapped.

Typed `Result<TSuccess, TError>` results can pass a `validationSelector` to `ToNoContentHttpResult`,
`ToCreatedHttpResult` and `ToAcceptedHttpResult` (and the MVC `*ActionResult` equivalents): a
non-null `ValidationErrors` renders the `400` `errors` map on failure while success keeps the
named status. `ToCreatedHttpResult` and `ToCreatedActionResult` also accept a
`Func<TSuccess, string>` `locationFactory` for a value-driven `Location`; a factory that returns
`null` throws `InvalidOperationException`. `validationErrors.ToProblemHttpResult()` and
`ToProblemActionResult()` render a `ValidationErrors` directly.

## Opt-in endpoint response metadata

For Minimal API handlers that explicitly return converted `IResult` responses, replace repeated
`Produces<T>()` and `ProducesProblem()` calls with `ProducesResult<T>()` (JSON body) or
`ProducesResult()` (no body). Specify only the statuses that the endpoint actually emits.

```text
app.MapPost("/orders", () => Result<int>.Success(7).ToCreatedHttpResult("/orders/7"))
    .ProducesResult<int>(201, 400, 403, 404, 409);

app.MapDelete("/orders/7", () => Result.Success().ToNoContentHttpResult())
    .ProducesResult(204, 404);
```

The helper adds native ASP.NET Core response metadata only. It never changes the handler,
MVC, error mapping, success status, or response serialization. The success status must be 2xx;
the JSON-body overload excludes 204/205. Problem statuses must be 4xx or 5xx.

Native response metadata already present for a status wins, including metadata inferred from a
handler's return type. Native conventions can appear before or after this helper; repeated helper
calls and repeated problem codes do not add another entry for a documented status. To describe
a validation failure carrying an `errors` map, use the existing native
`ProducesValidationProblem()` convention alongside the helper. It takes precedence over a plain
400 ProblemDetails entry requested by the helper. Select the appropriate schema for each status;
the helper does not infer a business error or build a union of multiple schemas for one status.
For non-JSON responses or to override existing handler metadata, use the framework's explicit
`Produces` conventions instead. Metadata is consumed by API Explorer/OpenAPI tooling already
installed by the application; the package does not add an OpenAPI generator or dependency.

### Explicit error catalog metadata

When a factory opts in to `[GenerateErrorCatalog]`, select only the codes a route is
known to emit. Project the selected entries' `Code` and `Type` into
`ProducesResultErrors`; no runtime dependency on the source generator is needed.
For example, after selecting from the generated catalog:

```text
app.MapGet("/orders", () => Result<int>.Failure(OrderErrors.Missing()))
    .WithResultMapping<int>()
    .ProducesResult<int>(200)
    .ProducesResultErrors(OrderErrors.ErrorCatalog.Entries
        .Where(entry => entry.Code == "ORDERS_MISSING")
        .Select(entry => (entry.Code, entry.Type)));
```

The same endpoint, application and default precedence used by the contextual converter
determines each selected code's status at endpoint construction. Repeated selections
produce a deterministic union of ordinally sorted codes per status; contradictory categories
for the same code, blank codes and invalid error types fail configuration. A selected
status documented explicitly elsewhere (including native inferred metadata,
`ProducesResult`, `ProducesProblem` or `ProducesValidationProblem`) remains untouched,
regardless of convention order. Use the existing explicit metadata for a custom per-call
status selector or another runtime response shape. A generated catalog is only a list of
possibilities; neither it nor the helper proves that every failure is declared.

The helper contributes standard ProblemDetails response metadata for undeclared statuses,
and `ResultErrorResponseMetadata` carrying the status and immutable known-code list.
The runtime JSON code remains the top-level `code` extension. No message templates,
error detail values, instance values or examples are copied to the documentation.

A consumer can optionally enrich the real OpenAPI document with an operation transformer.
The [tested .NET 10 example](https://github.com/sergteje/ResulTus/blob/main/tests/ResulTus.AspNetCore.Tests/ResultErrorOpenApiDocumentTests.cs)
uses `Microsoft.AspNetCore.OpenApi` 10.0.16 and `Microsoft.OpenApi` 2.13.1 (both MIT);
register its `ResultErrorCodesTransformer.TransformAsync` through
`AddOpenApi(options => options.AddOperationTransformer(...))`. It reads metadata from
`context.Description.ActionDescriptor.EndpointMetadata`, adds a response extension
`x-result-error-codes` containing a JSON string array only to helper-owned ProblemDetails
responses, and leaves manually supplied extensions untouched. Do not model this list as
an enum restriction: additional dynamic codes can still occur at runtime. Keep standard
ProblemDetails schema properties but never supply sensitive examples or raw values.

Framework metadata and status mapping are supported on .NET 8–11. The optional document
transformer example is tested on .NET 10; other OpenAPI library versions can have differing
object model APIs. .NET 8 requires the application's own OpenAPI document generator.
Neither OpenAPI package is a dependency of ResulTus.AspNetCore or Core.

## Status mapping

`ResultHttpStatus.GetStatusCode` is the default, total mapping:

| `ErrorType` | Status |
| --- | --- |
| `Validation` | `400 Bad Request` |
| `Unauthorized` | `401 Unauthorized` |
| `Forbidden` | `403 Forbidden` |
| `NotFound` | `404 Not Found` |
| `Conflict` | `409 Conflict` |
| `Cancelled` | `499 Client Closed Request` |
| `Timeout` | `504 Gateway Timeout` |
| `Failure`, `Unexpected`, `None` | `500 Internal Server Error` |

An undefined `ErrorType` value also falls back to `500`, so no request throws because of an
unmapped category. `ResultHttpStatus` is public, so a selector can delegate to it for the cases it
does not override.

## The ProblemDetails document

A failure renders these members:

| Member | Value |
| --- | --- |
| `status` | The mapped status code. |
| `title` | The reason phrase for that status (`"Not Found"`, …). |
| `detail` | The error's message, omitted entirely when the error carries none — not an empty string. |
| `code` | An extension member carrying the error's code. |
| `type` | Left unset. RFC 9457 defaults it to `about:blank`, and the package does not invent a URI scheme. |

Validation failures get their own document: status `400`, title `"Bad Request"`, no `detail` —
there is no single message that honestly summarizes several field failures — and an `errors`
extension mapping each field name to its messages. An object-level issue uses the empty field name,
the same convention ASP.NET Core's `ModelState` uses:

```csharp
using Microsoft.AspNetCore.Mvc;
using ResulTus;
using ResulTus.AspNetCore;
using ResulTus.Validation;

[ApiController]
[Route("products")]
public sealed class ProductValidationController : ControllerBase
{
    [HttpPost]
    public ActionResult<string> Create(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            var errors = new ValidationErrors(
            [
                new ValidationIssue("Name", "required"),
                new ValidationIssue("", "the request must name a product"),
            ]);

            return Result<string, ValidationErrors>.Failure(errors).ToActionResult();
        }

        return Result<string, ValidationErrors>.Success(name).ToActionResult();
    }
}
```

The validation family is `Result<T, ValidationErrors>` only, and it has the two parameterless
overloads `ToHttpResult()` and `ToActionResult()` — a validation failure is always `400`.

### Server error detail policy (opt-in)

The default conversions still copy `Error.Message` into `ProblemDetails.Detail`, including for
server errors, so existing consumers keep their response contract. In production, apply
`WithProblemDetailsPolicy(HttpContext)` to the converted `IResult`, `IActionResult`, or
`ActionResult<T>` before returning it. For example, a controller can return
`result.ToActionResult().WithProblemDetailsPolicy(HttpContext)`. On a Minimal API route,
register `WithProblemDetailsPolicy()` **before** `WithResultMapping()` so the policy receives the
converted response as the endpoint-filter pipeline unwinds. It also works on routes returning
an explicit `Results.Problem(...)` result.

The policy omits the detail of every HTTP 500–599 problem (including a custom selected status),
retains the status and code, and sets `traceId` to `Activity.Current?.Id ?? HttpContext.TraceIdentifier`,
matching ASP.NET Core's default correlation convention. Log that same expression on the server
for correlation; the policy does not log the error itself. A custom ProblemDetails writer or
customization can change the final response and should honor the policy. Client errors and
success responses are unchanged by this policy. Only
pass `includeServerErrorDetails: true` in a trusted diagnostic environment, for example when
`app.Environment.IsDevelopment()` is true. Do not store secrets in error codes, custom
ProblemDetails extensions, or other response fields: this policy redacts only `detail`.
It is per-response or per-route, not global exception-handling middleware.

### Client problem localization (opt-in)

Implement `IResultProblemDetailsLocalizer` to translate stable identifiers into safe display
text. Register it explicitly with normal ASP.NET Core DI, or attach a shared, thread-safe
instance to endpoint conventions with `WithResultProblemDetailsLocalizer(localizer)`.
`WithResultMapping()` uses the selected localizer for failures only; unrelated values and success
responses keep their existing behavior.

For explicit failure branches, call `error.ToLocalizedProblemHttpResult(HttpContext)` in
Minimal APIs or `error.ToLocalizedProblemActionResult(HttpContext)` in MVC. The latter returns
an `ObjectResult` suitable for typed MVC actions. The optional per-call localizer takes precedence
over the last endpoint localizer metadata, then the application's registered service (which may
be scoped). The optional per-call status selector is independent and uses the existing contextual
mapping when omitted. Context-free adapters, including explicit 201/202/204 success-shape helpers,
remain unchanged. Use the existing Result match/projection to select the success adapter and
the explicit localized failure adapter when combining a custom success shape with localization.

The provider's `LocalizeProblem` receives only the error code, original error category, final
client-error HTTP status and read-only request UI culture. Request localization's culture feature
is used when available; otherwise the current UI culture is read without modification. A provider
can implement culture fallback itself (for example via existing resource services and an explicit
culture); this package bundles no localization resources or new runtime dependency. A null/blank
title retains the canonical title; a null/blank detail is omitted rather than falling back to
`Error.Message`. Codes, type, status and extensions remain unchanged. Provider exceptions,
including cancellation, propagate unchanged.

Final non-client statuses, including any error mapped to 5xx, bypass the provider. Keep applying
the existing production server-detail policy to redact server details and attach trace IDs;
localization does not replace it or enable diagnostic server details.

For explicit structured validation errors, use the same two localized problem helpers on the
existing `ValidationErrors`. The provider's `LocalizeValidationMessage` receives only an existing
nonblank issue code and culture. Uncoded issues or missing translations retain their already-public
validation messages. Field paths, issue order, code objects and the existing 400 JSON errors map
remain unchanged; no new wire field is introduced.

Without a configured localizer the original conversion is used. No request culture or
global culture is changed, and no arbitrary error or problem payload is given to the provider.

## Related packages

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — required
  dependency: the core result types.
- [`ResulTus.Validation`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Validation/README.md)
  — required dependency for the validation conversions.
- [`ResulTus.HttpClient`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.HttpClient/README.md)
  — the client-side counterpart: reads these problem documents into a result.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Full documentation on GitHub](https://github.com/sergteje/ResulTus#readme) — contract, guides,
  benchmarks.
- Guides: [error handling](https://github.com/sergteje/ResulTus/blob/main/docs/error-handling.md),
  [core concepts](https://github.com/sergteje/ResulTus/blob/main/docs/core-concepts.md),
  [getting started](https://github.com/sergteje/ResulTus/blob/main/docs/getting-started.md).

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
