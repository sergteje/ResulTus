// Copyright (c) ResulTus. All rights reserved.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.AspNetCore;

var endpoint = Result<string>.Failure(Error.NotFound("Missing")).ToHttpResult();
if (endpoint is not IStatusCodeHttpResult { StatusCode: 404 })
    throw new InvalidOperationException("HTTP result mapping failed.");

var page = new PagedResponse<int>([1, 2], page: 1, size: 2);
var success = Result<PagedResponse<int>>.Success(page).ToHttpResult();
if (success is not IStatusCodeHttpResult { StatusCode: 200 }
    || success is not IValueHttpResult value || !ReferenceEquals(value.Value, page))
    throw new InvalidOperationException("Pagination HTTP success mapping failed.");

var json = JsonSerializer.Serialize(page, PaginationConsumerJsonContext.Default.IntPage);
var roundtrip = JsonSerializer.Deserialize(json, PaginationConsumerJsonContext.Default.IntPage);
if (roundtrip is null || roundtrip.Items.Count != 2 || roundtrip.Total is not null)
    throw new InvalidOperationException("Pagination metadata roundtrip failed.");

var cursor = new CursorPageResponse<int>([], size: 4, nextCursor: "next");
var cursorJson = JsonSerializer.Serialize(cursor, PaginationConsumerJsonContext.Default.IntCursorPage);
var cursorRoundtrip = JsonSerializer.Deserialize(cursorJson, PaginationConsumerJsonContext.Default.IntCursorPage);
if (cursorRoundtrip is null || cursorRoundtrip.NextCursor != "next" || cursorRoundtrip.Items.Count != 0)
    throw new InvalidOperationException("Cursor pagination metadata roundtrip failed.");

var builder = WebApplication.CreateSlimBuilder();
builder.Services.AddResultHttpPolicy(new ResultHttpPolicy(codeStatuses: [new("Missing", 418)]));
await using var app = builder.Build();
app.MapGet("/documented", () => Result<int>.Success(1).ToCreatedHttpResult("/1"))
    .ProducesResult<int>(201, 400, 404, 404)
    .ProducesValidationProblem()
    .WithResultHttpPolicy(new ResultHttpPolicy(typeStatuses: [new(ErrorType.NotFound, 422)]));
app.MapGet("/catalog", (HttpContext context) => Result.Failure(Error.NotFound("Missing"))
        .ToHttpResult(context.GetResultStatusSelector()))
    .ProducesResultErrors([("Missing", ErrorType.NotFound), ("AlsoMissing", ErrorType.NotFound)]);
var responses = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
    .OfType<RouteEndpoint>().Single(route => route.RoutePattern.RawText == "/documented")
    .Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>();
if (responses.Count != 3 || responses.Single(response => response.StatusCode == 201).Type != typeof(int)
    || responses.Single(response => response.StatusCode == 400).Type != typeof(HttpValidationProblemDetails))
    throw new InvalidOperationException("Result endpoint metadata failed.");

var documented = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
    .OfType<RouteEndpoint>().Single(route => route.RoutePattern.RawText == "/documented");
var request = new DefaultHttpContext { RequestServices = app.Services };
var globalResult = Result.Failure(Error.NotFound("Missing")).ToHttpResult(request.GetResultStatusSelector());
request.SetEndpoint(documented);
var endpointResult = Result.Failure(Error.NotFound("Missing")).ToHttpResult(request.GetResultStatusSelector());
if (globalResult is not IStatusCodeHttpResult { StatusCode: 418 }
    || endpointResult is not IStatusCodeHttpResult { StatusCode: 422 })
    throw new InvalidOperationException("HTTP policy precedence failed.");


var catalogRoute = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
    .OfType<RouteEndpoint>().Single(route => route.RoutePattern.RawText == "/catalog");
var errorMetadata = catalogRoute.Metadata.GetOrderedMetadata<ResultErrorResponseMetadata>();
if (errorMetadata.Count != 2
    || errorMetadata.Single(item => item.StatusCode == 404).ErrorCodes.Single() != "AlsoMissing"
    || errorMetadata.Single(item => item.StatusCode == 418).ErrorCodes.Single() != "Missing")
    throw new InvalidOperationException("Explicit catalog metadata failed without OpenAPI.");

var localizedError = Error.NotFound("Missing", "raw message").ToLocalizedProblemHttpResult(
    new DefaultHttpContext(), new PackedProblemLocalizer());
if (localizedError is not ProblemHttpResult { StatusCode: 404, ProblemDetails.Title: "safe missing", ProblemDetails.Detail: null } localized
    || !object.Equals(localized.ProblemDetails.Extensions["code"], "Missing"))
    throw new InvalidOperationException("Packed localization failed.");

file sealed class PackedProblemLocalizer : IResultProblemDetailsLocalizer
{
    public ResultProblemText LocalizeProblem(string code, ErrorType errorType, int statusCode, CultureInfo culture)
        => code == "Missing" && culture.IsReadOnly ? new("safe missing", null) : default;

    public string? LocalizeValidationMessage(string code, CultureInfo culture) => null;
}

[JsonSerializable(typeof(PagedResponse<int>), TypeInfoPropertyName = "IntPage")]
[JsonSerializable(typeof(CursorPageResponse<int>), TypeInfoPropertyName = "IntCursorPage")]
internal partial class PaginationConsumerJsonContext : JsonSerializerContext { }
