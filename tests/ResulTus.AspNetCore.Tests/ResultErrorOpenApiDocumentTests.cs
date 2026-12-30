// Copyright (c) ResulTus. All rights reserved.

#if NET10_0
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi;
using ResulTus.Validation;

namespace ResulTus.AspNetCore.Tests;

/// <summary>Exercises the optional first-party OpenAPI document generator without a network server.</summary>
public class ResultErrorOpenApiDocumentTests
{
    /// <summary>Real document statuses and declared codes agree with contextual Result responses.</summary>
    [Fact]
    public async Task OpenApiDocument_ShouldDescribeSelectedErrorsWithoutClaimingCompleteness()
    {
        EndpointDataSource? dataSource = null;
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddResultHttpPolicy(new ResultHttpPolicy(
            codeStatuses: [new("MISSING_A", 418)], typeStatuses: [new(ErrorType.Timeout, 503)]));
        builder.Services.AddOpenApi(options =>
        {
            // A consumer-provided declaration takes precedence over the optional augmentation.
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (context.Description.RelativePath == "manual-extension"
                    && operation.Responses is { } responses
                    && responses.TryGetValue("409", out var response) && response is OpenApiResponse concrete)
                {
                    concrete.Extensions ??= new Dictionary<string, IOpenApiExtension>();
                    concrete.Extensions["x-result-error-codes"] =
                        new JsonNodeExtension(new JsonArray(JsonValue.Create("MANUAL")));
                }

                return Task.CompletedTask;
            });
            options.AddOperationTransformer(ResultErrorCodesTransformer.TransformAsync);
        });
        // In-process host: supply the real mapped endpoints to API Explorer without starting
        // a listener or invoking a build-time document tool.
        builder.Services.AddSingleton<EndpointDataSource>(_ =>
            dataSource ?? throw new InvalidOperationException("The document endpoints are not mapped."));

        await using var app = builder.Build();
        app.MapGet("/orders/{mode}", (HttpContext context, string mode) => SelectResult(mode)
                .ToHttpResult(context.GetResultStatusSelector()))
            .ProducesResult<int>(200)
            .ProducesResultErrors(CatalogFixture.ErrorCatalog.Entries.Where(item => item.Code != "UNSELECTED")
                .Select(item => (item.Code, item.Type)))
            .WithResultHttpPolicy(new ResultHttpPolicy(typeStatuses: [new(ErrorType.NotFound, 422)]));
        app.MapGet("/validation", () => Result<int, ValidationErrors>.Failure(
                new ValidationErrors([new ValidationIssue("Name", "required")])).ToHttpResult())
            .ProducesResult<int>(200)
            .ProducesResultErrors([("INVALID", ErrorType.Validation)])
            .ProducesValidationProblem();
        app.MapGet("/manual", () => Results.Text("not found", statusCode: 404))
            .ProducesResultErrors([("MISSING_B", ErrorType.NotFound)])
            .Produces<string>(404, "text/plain");
        app.MapGet("/manual-extension", () => Result<int>.Failure(CatalogFixture.Conflict()).ToHttpResult())
            .ProducesResultErrors([("CONFLICT", ErrorType.Conflict)]);
        app.MapOpenApi();
        var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).ToArray();
        dataSource = new DefaultEndpointDataSource(endpoints);

        var openApi = await InvokeAsync(app, endpoints, "/openapi/{documentName}.json", ("documentName", "v1"));
        openApi.Status.Should().Be(200);
        using var document = JsonDocument.Parse(openApi.Body);
        var paths = document.RootElement.GetProperty("paths");
        var orders = Responses(paths, "/orders/{mode}");
        orders.EnumerateObject().Select(response => response.Name).Order(StringComparer.Ordinal)
            .Should().Equal("200", "409", "422", "503");
        ReadCodes(orders.GetProperty("409")).Should().Equal("CONFLICT");
        ReadCodes(orders.GetProperty("422")).Should().Equal("MISSING_A", "MISSING_B");
        ReadCodes(orders.GetProperty("503")).Should().Equal("SLOW");
        var successSchema = orders.GetProperty("200").GetProperty("content").GetProperty("application/json")
            .GetProperty("schema");
        var successType = successSchema.GetProperty("type");
        // The default web JSON options allow numeric strings on input. ASP.NET's
        // JSON Schema 3.1 represents int as the precise integer/string union.
        if (successType.ValueKind == JsonValueKind.Array)
        {
            successType.EnumerateArray().Select(type => type.GetString()).Order(StringComparer.Ordinal)
                .Should().Equal("integer", "string");
        }
        else
        {
            successType.GetString().Should().Be("integer");
        }

        successSchema.GetProperty("format").GetString().Should().Be("int32");
        foreach (var status in new[] { "409", "422", "503" })
        {
            orders.GetProperty(status).GetProperty("content").GetProperty("application/problem+json")
                .TryGetProperty("schema", out _).Should().BeTrue();
        }

        var validation = Responses(paths, "/validation").GetProperty("400");
        validation.TryGetProperty("x-result-error-codes", out _).Should().BeFalse();
        var validationSchema = validation.GetProperty("content").GetProperty("application/problem+json").GetProperty("schema");
        var validationProperties = validationSchema.TryGetProperty("$ref", out var reference)
            ? document.RootElement.GetProperty("components").GetProperty("schemas")
                .GetProperty(reference.GetString()!.Split('/')[^1]).GetProperty("properties")
            : validationSchema.GetProperty("properties");
        validationProperties.TryGetProperty("errors", out _).Should().BeTrue();
        var manual = Responses(paths, "/manual").GetProperty("404");
        manual.TryGetProperty("x-result-error-codes", out _).Should().BeFalse();
        manual.GetProperty("content").TryGetProperty("text/plain", out _).Should().BeTrue();
        ReadCodes(Responses(paths, "/manual-extension").GetProperty("409")).Should().Equal("MANUAL");

        openApi.Body.Should().NotContain("PRIVATE_TEMPLATE").And.NotContain("UNSELECTED")
            .And.NotContain("DYNAMIC_UNKNOWN");
        foreach (var (mode, code, status) in new[]
                 {
                     ("a", "MISSING_A", 422), ("b", "MISSING_B", 422),
                     ("conflict", "CONFLICT", 409), ("slow", "SLOW", 503),
                     ("dynamic", "DYNAMIC_UNKNOWN", 503),
                 })
        {
            var response = await InvokeAsync(app, endpoints, "/orders/{mode}", ("mode", mode));
            response.Status.Should().Be(status);
            using var problem = JsonDocument.Parse(response.Body);
            problem.RootElement.GetProperty("code").GetString().Should().Be(code);
        }

        var success = await InvokeAsync(app, endpoints, "/orders/{mode}", ("mode", "ok"));
        success.Status.Should().Be(200);
        success.Body.Should().Be("42");
        var actualValidation = await InvokeAsync(app, endpoints, "/validation");
        actualValidation.Status.Should().Be(400);
        using var validationProblem = JsonDocument.Parse(actualValidation.Body);
        validationProblem.RootElement.GetProperty("errors").GetProperty("Name")[0]
            .GetString().Should().Be("required");
    }

    /// <summary>The actual restored graph adds exactly the two approved OpenAPI packages to net10 tests.</summary>
    [Fact]
    public void OpenApiRestoreGraph_ShouldUseOnlyApprovedVersionsAndDependencies()
    {
        using var graph = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "openapi-test-assets.json")));
        var targets = graph.RootElement.GetProperty("targets");
        var target = targets.GetProperty("net10.0");
        var exact = new[] { "Microsoft.AspNetCore.OpenApi/10.0.16", "Microsoft.OpenApi/2.13.1" };
        foreach (var framework in targets.EnumerateObject())
        {
            var packages = framework.Value.EnumerateObject().Select(item => item.Name)
                .Where(name => name.StartsWith("Microsoft.AspNetCore.OpenApi/", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("Microsoft.OpenApi", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (framework.Name == "net10.0")
            {
                packages.Order(StringComparer.Ordinal).Should().Equal(exact);
            }
            else
            {
                packages.Should().BeEmpty();
            }
        }

        var generator = target.GetProperty(exact[0]);
        generator.GetProperty("dependencies").EnumerateObject()
            .Select(dependency => dependency.Name).Should().Equal("Microsoft.OpenApi");
        var model = target.GetProperty(exact[1]);
        if (model.TryGetProperty("dependencies", out var dependencies))
        {
            dependencies.EnumerateObject().Should().BeEmpty();
        }

        var product = Assert.Single(target.EnumerateObject(), package =>
            package.Name.StartsWith("ResulTus.AspNetCore/", StringComparison.Ordinal));
        product.Value.GetProperty("dependencies").EnumerateObject()
            .Should().NotContain(item => item.Name.Contains("OpenApi", StringComparison.OrdinalIgnoreCase));
        if (graph.RootElement.TryGetProperty("logs", out var logs))
        {
            logs.EnumerateArray().Should().NotContain(item =>
                item.GetProperty("code").GetString()!.StartsWith("NU19", StringComparison.Ordinal));
        }
    }

    private static Result<int> SelectResult(string mode) => mode switch
    {
        "a" => Result<int>.Failure(CatalogFixture.MissingA()),
        "b" => Result<int>.Failure(CatalogFixture.MissingB()),
        "conflict" => Result<int>.Failure(CatalogFixture.Conflict()),
        "slow" => Result<int>.Failure(CatalogFixture.Slow()),
        "dynamic" => Result<int>.Failure(Error.Timeout("DYNAMIC_UNKNOWN")),
        _ => Result<int>.Success(42),
    };

    private static JsonElement Responses(JsonElement paths, string path)
        => paths.GetProperty(path).GetProperty("get").GetProperty("responses");

    private static IEnumerable<string?> ReadCodes(JsonElement response)
        => response.GetProperty("x-result-error-codes").EnumerateArray().Select(item => item.GetString());

    private static async Task<EndpointResponse> InvokeAsync(WebApplication app, Endpoint[] endpoints,
        string route, params (string Key, string Value)[] values)
    {
        var endpoint = endpoints.OfType<RouteEndpoint>().Single(item => item.RoutePattern.RawText == route);
        using var scope = app.Services.CreateScope();
        using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Method = HttpMethods.Get;
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("localhost");
        context.Response.Body = body;
        var path = route;
        foreach (var (key, value) in values)
        {
            context.Request.RouteValues[key] = value;
            path = path.Replace("{" + key + "}", value, StringComparison.Ordinal);
        }

        context.Request.Path = path;
        context.SetEndpoint(endpoint);
        await endpoint.RequestDelegate!(context);
        body.Position = 0;
        using var reader = new StreamReader(body);
        return new EndpointResponse(context.Response.StatusCode,
            await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
    }
}

// Consumer-owned example, compiled and exercised against the real optional .NET 10 OpenAPI generator.
// It augments only helper-owned responses, and never overwrites a consumer-provided extension.
internal static class ResultErrorCodesTransformer
{
    internal static Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var metadata in context.Description.ActionDescriptor.EndpointMetadata.OfType<ResultErrorResponseMetadata>())
        {
            if (operation.Responses is not { } responses
                || !responses.TryGetValue(metadata.StatusCode.ToString(CultureInfo.InvariantCulture), out var response)
                || response is not OpenApiResponse concrete
                || concrete.Content?.ContainsKey("application/problem+json") != true)
            {
                continue;
            }

            concrete.Extensions ??= new Dictionary<string, IOpenApiExtension>();
            concrete.Extensions.TryAdd("x-result-error-codes", new JsonNodeExtension(
                new JsonArray(metadata.ErrorCodes.Select(code => (JsonNode?)JsonValue.Create(code)).ToArray())));
        }

        return Task.CompletedTask;
    }
}
#endif
