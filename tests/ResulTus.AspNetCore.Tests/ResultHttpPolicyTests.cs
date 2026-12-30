// Copyright (c) ResulTus. All rights reserved.

using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ResulTus.Validation;

namespace ResulTus.AspNetCore.Tests;

/// <summary>Explicit HTTP mapping policies compose without changing the existing conversion contract.</summary>
public class ResultHttpPolicyTests
{
    private static ResultHttpPolicy GlobalPolicy() => new(
        codeStatuses: new Dictionary<string, int> { ["same"] = 418, ["global-only"] = 410, ["server"] = 503, ["client"] = 409 },
        typeStatuses: new Dictionary<ErrorType, int> { [ErrorType.NotFound] = 411, [ErrorType.Validation] = 422 });

    private static ResultHttpPolicy EndpointPolicy() => new(
        codeStatuses: new Dictionary<string, int> { ["same"] = 409 },
        typeStatuses: new Dictionary<ErrorType, int> { [ErrorType.NotFound] = 412 });

    /// <summary>GIVEN mutable inputs, THEN the policy copies them and matches codes ordinally before types.</summary>
    [Fact]
    public void Policy_ShouldCopyRulesAndUseOrdinalCodeBeforeType()
    {
        var codes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["same"] = 409 };
        var types = new Dictionary<ErrorType, int> { [ErrorType.NotFound] = 412 };
        var policy = new ResultHttpPolicy(codes, types);
        codes["same"] = 500;
        types.Clear();

        Assert.True(policy.TryGetStatusCode(Error.NotFound("same"), out var exact));
        Assert.Equal(409, exact);
        Assert.True(policy.TryGetStatusCode(Error.NotFound("SAME"), out var byType));
        Assert.Equal(412, byType);
        Assert.False(policy.TryGetStatusCode(Error.Forbidden("SAME"), out var absent));
        Assert.Equal(0, absent);
    }

    /// <summary>GIVEN invalid rule values, THEN construction rejects them before application registration.</summary>
    [Theory]
    [InlineData(399)]
    [InlineData(600)]
    public void Policy_ShouldRejectNonErrorStatuses(int status)
    {
        Assert.Equal("codeStatuses", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ResultHttpPolicy(codeStatuses: [new("same", status)])).ParamName);
        Assert.Equal("typeStatuses", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ResultHttpPolicy(typeStatuses: [new(ErrorType.NotFound, status)])).ParamName);
    }

    /// <summary>GIVEN duplicate, blank or undefined keys, THEN registration cannot construct an ambiguous policy.</summary>
    [Fact]
    public void Policy_ShouldRejectInvalidOrDuplicateKeys()
    {
        Assert.Equal("codeStatuses", Assert.Throws<ArgumentException>(() =>
            new ResultHttpPolicy(codeStatuses: [new("same", 404), new("same", 409)])).ParamName);
        Assert.Equal("codeStatuses", Assert.Throws<ArgumentException>(() =>
            new ResultHttpPolicy(codeStatuses: [new(" ", 404)])).ParamName);
        Assert.Equal("codeStatuses", Assert.Throws<ArgumentException>(() =>
            new ResultHttpPolicy(codeStatuses: [new(null!, 404)])).ParamName);
        Assert.Equal("typeStatuses", Assert.Throws<ArgumentException>(() =>
            new ResultHttpPolicy(typeStatuses: [new(ErrorType.None, 404)])).ParamName);
        Assert.Equal("typeStatuses", Assert.Throws<ArgumentException>(() =>
            new ResultHttpPolicy(typeStatuses: [new((ErrorType)255, 404)])).ParamName);
        Assert.Equal("typeStatuses", Assert.Throws<ArgumentException>(() =>
            new ResultHttpPolicy(typeStatuses: [new(ErrorType.NotFound, 404), new(ErrorType.NotFound, 404)])).ParamName);
    }

    /// <summary>GIVEN registration and context errors, THEN duplicate globals and null arguments are rejected.</summary>
    [Fact]
    public void PolicyRegistrations_ShouldRejectInvalidArgumentsAndDuplicateGlobal()
    {
        var services = new ServiceCollection();
        var policy = new ResultHttpPolicy();
        Assert.Throws<ArgumentNullException>(() => ResultHttpPolicyExtensions.AddResultHttpPolicy(null!, policy));
        Assert.Throws<ArgumentNullException>(() => services.AddResultHttpPolicy(null!));
        Assert.Same(services, services.AddResultHttpPolicy(policy));
        Assert.Throws<InvalidOperationException>(() => services.AddResultHttpPolicy(new ResultHttpPolicy()));
        Assert.Single(services);
        Assert.Throws<ArgumentNullException>(() => ResultHttpPolicyExtensions.WithResultHttpPolicy<RouteHandlerBuilder>(null!, policy));
        Assert.Throws<ArgumentNullException>(() => ResultHttpPolicyExtensions.GetResultStatusSelector(null!));
        Assert.Equal(404, new DefaultHttpContext().GetResultStatusSelector()(Error.NotFound("missing")));
    }

    /// <summary>GIVEN actual mapped routes, THEN all precedence levels and tier conversions remain isolated.</summary>
    [Fact]
    public async Task MinimalRoutes_ShouldApplyPerCallEndpointGlobalAndDefault()
    {
        var endpointPolicy = EndpointPolicy();
        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/endpoint-code", () => Result.Failure(Error.NotFound("same", "detail")))
                .WithResultMapping().WithResultHttpPolicy(endpointPolicy);
            routes.MapGet("/endpoint-type", () => Result<int>.Failure(Error.NotFound("global-only", "detail")))
                .WithResultHttpPolicy(endpointPolicy).WithResultMapping<int>();
            routes.MapGet("/global-code", () => Result.Failure(Error.NotFound("same", "detail"))).WithResultMapping();
            routes.MapGet("/global-type", () => Result.Failure(Error.NotFound("SAME", "detail"))).WithResultMapping();
            routes.MapGet("/fallback-global", () => Result.Failure(Error.Conflict("global-only", "detail")))
                .WithResultHttpPolicy(endpointPolicy).WithResultMapping();
            routes.MapGet("/default", () => Result.Failure(Error.Forbidden("none", "detail"))).WithResultMapping();
            routes.MapGet("/per-call", () => Result.Failure(Error.NotFound("same", "detail")).ToHttpResult(_ => 451))
                .WithResultHttpPolicy(endpointPolicy).WithResultMapping();
            routes.MapGet("/legacy-direct", () => Result.Failure(Error.NotFound("same", "detail")).ToHttpResult())
                .WithResultHttpPolicy(endpointPolicy);
            routes.MapGet("/typed", () => Result<int, string>.Failure("same"))
                .WithResultHttpPolicy(endpointPolicy).WithResultMapping<int, string>(code => Error.NotFound(code, "detail"));
            routes.MapGet("/redacted", () => Result.Failure(Error.Conflict("server", "diagnostic detail")))
                .WithProblemDetailsPolicy().WithResultMapping();
            routes.MapGet("/final-client", () => Result.Failure(Error.Failure("client", "detail")))
                .WithProblemDetailsPolicy().WithResultMapping();
            routes.MapGet("/success", () => Result<int, string>.Success(42))
                .WithResultMapping<int, string>(UnexpectedProjection);
            routes.MapGet("/created", (HttpContext context) => Result<int, string>.Success(42)
                .ToCreatedHttpResult("/items/42", UnexpectedProjection, context.GetResultStatusSelector()));
            routes.MapGet("/accepted", (HttpContext context) => Result<int, string>.Success(42)
                .ToAcceptedHttpResult(UnexpectedProjection, context.GetResultStatusSelector()));
            routes.MapGet("/no-content", (HttpContext context) => Result<int, string>.Success(42)
                .ToNoContentHttpResult(UnexpectedProjection, context.GetResultStatusSelector()));
            routes.MapGet("/validation", (HttpContext context) => Result<int, AppError>.Failure(
                    new AppError("same", "detail", new ValidationErrors([new ValidationIssue("Name", "required")])))
                .ToHttpResult(error => error.ToError(), error => error.Errors, context.GetResultStatusSelector()));
        }, configure: services => services.AddResultHttpPolicy(GlobalPolicy()));

        // Different route policies and no-policy fallbacks may run concurrently.
        (string Path, int Status)[] expected =
        [
            ("/endpoint-code", 409), ("/endpoint-type", 412), ("/global-code", 418),
            ("/global-type", 411), ("/fallback-global", 410), ("/default", 403),
            ("/per-call", 451), ("/legacy-direct", 404), ("/typed", 409),
        ];
        var responses = await Task.WhenAll(expected.Select(async item => (item.Status, await app.InvokeAsync(item.Path))));
        foreach (var (status, response) in responses)
        {
            Assert.Equal(status, response.Status);
            using var json = JsonDocument.Parse(response.Body);
            Assert.Equal(status, json.RootElement.GetProperty("status").GetInt32());
            Assert.Equal("detail", json.RootElement.GetProperty("detail").GetString());
        }

        var redacted = await app.InvokeAsync("/redacted");
        Assert.Equal(503, redacted.Status);
        using var redactedJson = JsonDocument.Parse(redacted.Body);
        Assert.Equal("server", redactedJson.RootElement.GetProperty("code").GetString());
        Assert.False(redactedJson.RootElement.TryGetProperty("detail", out _));
        Assert.False(string.IsNullOrWhiteSpace(redactedJson.RootElement.GetProperty("traceId").GetString()));

        var finalClient = await app.InvokeAsync("/final-client");
        Assert.Equal(409, finalClient.Status);
        AssertClientProblem(finalClient.Body, 409, "client");

        Assert.Equal(new EndpointResponse(200, "42"), await app.InvokeAsync("/success"));
        Assert.Equal(new EndpointResponse(201, "42", "/items/42"), await app.InvokeAsync("/created"));
        Assert.Equal(new EndpointResponse(202, "42"), await app.InvokeAsync("/accepted"));
        Assert.Equal(new EndpointResponse(204, ""), await app.InvokeAsync("/no-content"));

        var validation = await app.InvokeAsync("/validation");
        Assert.Equal(400, validation.Status);
        using var validationJson = JsonDocument.Parse(validation.Body);
        Assert.Equal("required", validationJson.RootElement.GetProperty("errors").GetProperty("Name")[0].GetString());
    }

    /// <summary>GIVEN nested conventions and an explicit route, THEN the last endpoint metadata is the selected policy.</summary>
    [Fact]
    public async Task EndpointMetadata_ShouldUseTheMostSignificantPolicy()
    {
        await using var app = MappedApp.Create(routes =>
        {
            var group = routes.MapGroup("/group").WithResultHttpPolicy(GlobalPolicy());
            group.MapGet("/problem", () => Result.Failure(Error.NotFound("same")))
                .WithResultHttpPolicy(new ResultHttpPolicy(codeStatuses: [new("same", 410)]))
                .WithResultHttpPolicy(EndpointPolicy()).WithResultMapping();
        });
        Assert.Equal(409, (await app.InvokeAsync("/group/problem")).Status);
    }

    /// <summary>GIVEN mapping delegates throw or cancel, THEN the opt-in policy never translates control flow into a result.</summary>
    [Fact]
    public async Task Filter_ShouldPreserveCancellationAndProjectorExceptions()
    {
        using var provider = new ServiceCollection().AddResultHttpPolicy(GlobalPolicy()).BuildServiceProvider();
        var context = new DefaultEndpointFilterInvocationContext(new DefaultHttpContext { RequestServices = provider }, []);
        var filter = new ResultEndpointFilter<int, string>(_ => throw new InvalidOperationException("projector"));
        var failure = Result<int, string>.Failure("same");
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await filter.InvokeAsync(context, _ => ValueTask.FromResult<object?>(failure)));
        var cancellation = new OperationCanceledException(TestContext.Current.CancellationToken);
        var observed = await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await filter.InvokeAsync(context, _ => ValueTask.FromException<object?>(cancellation)));
        Assert.Same(cancellation, observed);
        var success = await filter.InvokeAsync(context, _ => ValueTask.FromResult<object?>(Result<int, string>.Success(42)));
        Assert.IsAssignableFrom<IResult>(success);
    }

    /// <summary>GIVEN two independently configured applications, THEN their global policies never bleed across requests.</summary>
    [Fact]
    public async Task GlobalPolicies_ShouldStayApplicationLocal()
    {
        static void Map(WebApplication routes) => routes.MapGet("/problem", () => Result.Failure(Error.NotFound("same"))).WithResultMapping();
        await using var first = MappedApp.Create(Map, configure: services => services.AddResultHttpPolicy(GlobalPolicy()));
        await using var second = MappedApp.Create(Map, configure: services => services.AddResultHttpPolicy(new ResultHttpPolicy()));
        var responses = await Task.WhenAll(first.InvokeAsync("/problem"), second.InvokeAsync("/problem"));
        Assert.Equal(418, responses[0].Status);
        Assert.Equal(404, responses[1].Status);
        RouteHandlerBuilder route = null!;
        await using var third = MappedApp.Create(routes => route = routes.MapGet("/problem", () => Result.Success()));
        Assert.Throws<ArgumentNullException>(() => route.WithResultHttpPolicy(null!));
    }

    /// <summary>GIVEN MVC endpoint conventions and explicit selectors, THEN actual controller responses use the same policy.</summary>
    [Theory]
    [InlineData(false, 418, 411)]
    [InlineData(true, 409, 412)]
    public async Task MvcRoutes_ShouldUseContextualPolicies(bool endpoint, int expectedCode, int expectedType)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(PolicyMvcController).Assembly);
        builder.Services.AddResultHttpPolicy(GlobalPolicy());
        await using var app = builder.Build();
        var controllers = app.MapControllers();
        if (endpoint)
        {
            controllers.WithResultHttpPolicy(EndpointPolicy());
        }

        var byCode = await InvokeMvcAsync(app, "/policy-mvc/code");
        var byType = await InvokeMvcAsync(app, "/policy-mvc/type");
        var perCall = await InvokeMvcAsync(app, "/policy-mvc/per-call");
        var fallback = await InvokeMvcAsync(app, "/policy-mvc/default");
        Assert.Equal(expectedCode, byCode.Status);
        Assert.Equal(expectedType, byType.Status);
        Assert.Equal(451, perCall.Status);
        Assert.Equal(403, fallback.Status);
        AssertClientProblem(byCode.Body, expectedCode, "same");
        AssertClientProblem(byType.Body, expectedType, "other");
        AssertClientProblem(perCall.Body, 451, "same");
        AssertClientProblem(fallback.Body, 403, "none");
        var redacted = await InvokeMvcAsync(app, "/policy-mvc/redacted");
        Assert.Equal(503, redacted.Status);
        using var body = JsonDocument.Parse(redacted.Body);
        Assert.Equal("server", body.RootElement.GetProperty("code").GetString());
        Assert.False(body.RootElement.TryGetProperty("detail", out _));
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("traceId").GetString()));

        var finalClient = await InvokeMvcAsync(app, "/policy-mvc/final-client");
        Assert.Equal(409, finalClient.Status);
        AssertClientProblem(finalClient.Body, 409, "client");

        var ok = await InvokeMvcAsync(app, "/policy-mvc/ok");
        Assert.Equal(200, ok.Status);
        Assert.Equal("42", ok.Body);
        var created = await InvokeMvcAsync(app, "/policy-mvc/created");
        Assert.Equal(201, created.Status);
        Assert.Equal("/items/42", created.Location);
        Assert.Equal("42", created.Body);
        var accepted = await InvokeMvcAsync(app, "/policy-mvc/accepted");
        Assert.Equal(202, accepted.Status);
        Assert.Equal("42", accepted.Body);
        var noContent = await InvokeMvcAsync(app, "/policy-mvc/no-content");
        Assert.Equal(204, noContent.Status);
        Assert.Empty(noContent.Body);

        var validation = await InvokeMvcAsync(app, "/policy-mvc/validation");
        Assert.Equal(400, validation.Status);
        using var validationJson = JsonDocument.Parse(validation.Body);
        Assert.Equal("required", validationJson.RootElement.GetProperty("errors").GetProperty("Name")[0].GetString());
    }

    private static Error UnexpectedProjection(string _) => throw new InvalidOperationException("Success must not project an error.");

    private static void AssertClientProblem(string body, int expectedStatus, string code)
    {
        using var json = JsonDocument.Parse(body);
        Assert.Equal(expectedStatus, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        Assert.Equal("detail", json.RootElement.GetProperty("detail").GetString());
        Assert.False(json.RootElement.TryGetProperty("traceId", out _));
    }

    private static async Task<(int Status, string Body, string Location)> InvokeMvcAsync(WebApplication app, string path)
    {
        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText?.TrimStart('/'), path.TrimStart('/'), StringComparison.Ordinal));
        var action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()!;
        await using var scope = app.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = path;
        foreach (var pair in action.RouteValues)
        {
            context.Request.RouteValues[pair.Key] = pair.Value;
        }
        context.SetEndpoint(endpoint);
        using var stream = new MemoryStream();
        context.Response.Body = stream;
        await endpoint.RequestDelegate!(context);
        stream.Position = 0;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return (context.Response.StatusCode, await reader.ReadToEndAsync(TestContext.Current.CancellationToken),
            context.Response.Headers.Location.ToString());
    }
}

/// <summary>Controller discovered by the real MVC application, exercising contextual conversions.</summary>
[Route("policy-mvc")]
public sealed class PolicyMvcController : ControllerBase
{
    /// <summary>Maps a code-specific error using the request policy.</summary>
    [HttpGet("code")]
    public IActionResult Code() => Result.Failure(Error.NotFound("same", "detail"))
        .ToActionResult(HttpContext.GetResultStatusSelector());

    /// <summary>Maps a typed error through the category fallback.</summary>
    [HttpGet("type")]
    public ActionResult<int> TypeRule() => Result<int, string>.Failure("other")
        .ToActionResult(code => Error.NotFound(code, "detail"), HttpContext.GetResultStatusSelector());

    /// <summary>Uses the highest-priority explicit per-call selector.</summary>
    [HttpGet("per-call")]
    public IActionResult PerCall() => Result.Failure(Error.NotFound("same", "detail")).ToActionResult(_ => 451);

    /// <summary>Falls back to the original status table.</summary>
    [HttpGet("default")]
    public IActionResult DefaultStatus() => Result.Failure(Error.Forbidden("none", "detail"))
        .ToActionResult(HttpContext.GetResultStatusSelector());

    /// <summary>Applies production server-detail redaction after status conversion.</summary>
    [HttpGet("redacted")]
    public ActionResult<int> Redacted() => Result<int>.Failure(Error.Conflict("server", "diagnostic detail"))
        .ToActionResult(HttpContext.GetResultStatusSelector()).WithProblemDetailsPolicy(HttpContext);

    /// <summary>Redaction follows the final HTTP status, not the original error category.</summary>
    [HttpGet("final-client")]
    public IActionResult FinalClient() => Result.Failure(Error.Failure("client", "detail"))
        .ToActionResult(HttpContext.GetResultStatusSelector()).WithProblemDetailsPolicy(HttpContext);

    /// <summary>Preserves the typed OK payload without invoking the error projector.</summary>
    [HttpGet("ok")]
    public ActionResult<int> OkItem() => Result<int, string>.Success(42)
        .ToActionResult(UnexpectedProjection, HttpContext.GetResultStatusSelector());

    /// <summary>Preserves the typed created response and Location header.</summary>
    [HttpGet("created")]
    public ActionResult<int> CreatedItem() => Result<int, string>.Success(42)
        .ToCreatedActionResult("/items/42", UnexpectedProjection, HttpContext.GetResultStatusSelector());

    /// <summary>Preserves the typed accepted response.</summary>
    [HttpGet("accepted")]
    public ActionResult<int> AcceptedItem() => Result<int, string>.Success(42)
        .ToAcceptedActionResult(UnexpectedProjection, HttpContext.GetResultStatusSelector());

    /// <summary>Preserves a bodyless typed success.</summary>
    [HttpGet("no-content")]
    public ActionResult<int> NoContentItem() => Result<int, string>.Success(42)
        .ToNoContentActionResult(UnexpectedProjection, HttpContext.GetResultStatusSelector());

    /// <summary>Preserves the explicit structured validation response.</summary>
    [HttpGet("validation")]
    public ActionResult<int> Validation() => Result<int, AppError>.Failure(
            new AppError("same", "detail", new ValidationErrors([new ValidationIssue("Name", "required")])))
        .ToActionResult(error => error.ToError(), error => error.Errors, HttpContext.GetResultStatusSelector());

    private static Error UnexpectedProjection(string _) => throw new InvalidOperationException("Success must not project an error.");
}
