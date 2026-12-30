// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ResulTus.Validation;

namespace ResulTus.AspNetCore.Tests;

/// <summary>Exercises the opt-in localizer through adapter output and mapped request delegates.</summary>
public class ProblemDetailsLocalizationTests
{
    /// <summary>GIVEN two outstanding requests, their UI cultures and stable machine-readable contracts stay isolated.</summary>
    [Fact]
    public async Task ConcurrentRequests_ShouldLocalizeIndependently()
    {
        var localizer = new TestProblemLocalizer("global");
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;

        async Task<Result<int>> Handle(HttpContext context, string culture)
        {
            SetCulture(context, culture);
            if (Interlocked.Increment(ref started) == 2)
            {
                gate.SetResult(true);
            }

            await gate.Task.WaitAsync(TestContext.Current.CancellationToken);
            return Result<int>.Failure(Error.NotFound("missing", "private description"));
        }

        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/es", (Func<HttpContext, Task<Result<int>>>)(context => Handle(context, "es-ES"))).WithResultMapping<int>();
            routes.MapGet("/en", (Func<HttpContext, Task<Result<int>>>)(context => Handle(context, "en-US"))).WithResultMapping<int>();
            routes.MapGet("/fallback", (HttpContext context) =>
            {
                SetCulture(context, "fr-FR");
                return Result.Failure(Error.NotFound("missing", "private description"));
            }).WithResultMapping();
            routes.MapGet("/legacy", () => Error.NotFound("missing", "private description").ToProblemHttpResult());
        }, configure: services => services.AddSingleton<IResultProblemDetailsLocalizer>(localizer));

        var first = app.InvokeAsync("/es");
        var second = app.InvokeAsync("/en");
        var responses = await Task.WhenAll(first, second)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        var legacy = await app.InvokeAsync("/legacy");
        using var baseline = JsonDocument.Parse(legacy.Body);
        foreach (var (response, culture) in responses.Zip(new[] { "es-ES", "en-US" }))
        {
            Assert.Equal(404, response.Status);
            using var json = JsonDocument.Parse(response.Body);
            var root = json.RootElement;
            Assert.Equal(404, root.GetProperty("status").GetInt32());
            Assert.Equal("missing", root.GetProperty("code").GetString());
            Assert.Equal(baseline.RootElement.TryGetProperty("type", out var baselineType),
                root.TryGetProperty("type", out var localizedType));
            if (baselineType.ValueKind != JsonValueKind.Undefined)
            {
                Assert.Equal(baselineType.GetString(), localizedType.GetString());
            }
            Assert.Equal($"global:{culture}:title", root.GetProperty("title").GetString());
            Assert.Equal($"global:{culture}:detail", root.GetProperty("detail").GetString());
            Assert.DoesNotContain("private description", response.Body, StringComparison.Ordinal);
        }

        var fallback = await app.InvokeAsync("/fallback");
        using var fallbackJson = JsonDocument.Parse(fallback.Body);
        Assert.Equal(404, fallback.Status);
        Assert.Equal("missing", fallbackJson.RootElement.GetProperty("code").GetString());
        Assert.Equal(baseline.RootElement.GetProperty("title").GetString(), fallbackJson.RootElement.GetProperty("title").GetString());
        Assert.False(fallbackJson.RootElement.TryGetProperty("detail", out _));
        Assert.Equal(new[] { "en-US", "es-ES", "fr-FR" },
            localizer.ProblemCalls.Select(call => call.Culture).OrderBy(value => value, StringComparer.Ordinal));
        Assert.All(localizer.ProblemCalls, call =>
        {
            Assert.Equal("missing", call.Code);
            Assert.Equal(ErrorType.NotFound, call.Type);
            Assert.Equal(404, call.Status);
            Assert.True(call.IsReadOnly);
        });
        Assert.Same(originalCulture, CultureInfo.CurrentCulture);
        Assert.Same(originalUiCulture, CultureInfo.CurrentUICulture);
    }

    /// <summary>GIVEN explicit, endpoint and DI localizers, the most specific wins independently of mapping.</summary>
    [Fact]
    public async Task Precedence_ShouldSelectLocalizerAndStatusIndependently()
    {
        var global = new TestProblemLocalizer("global");
        var outer = new TestProblemLocalizer("outer");
        var endpoint = new TestProblemLocalizer("endpoint");
        var perCall = new TestProblemLocalizer("per-call");
        var projections = 0;

        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/global", (HttpContext context) =>
            {
                SetCulture(context, "en-US");
                return Result.Failure(Error.NotFound("same", "raw"));
            }).WithResultMapping();
            var group = routes.MapGroup("").WithResultProblemDetailsLocalizer(outer);
            group.MapGet("/endpoint", (HttpContext context) =>
            {
                SetCulture(context, "en-US");
                return Result<int, string>.Failure("same");
            }).WithResultProblemDetailsLocalizer(endpoint)
                .WithResultHttpPolicy(new ResultHttpPolicy(typeStatuses: [new(ErrorType.NotFound, 422)]))
                .WithResultMapping<int, string>(code =>
                {
                    projections++;
                    return Error.NotFound(code, "raw");
                });
            group.MapGet("/per-call", (HttpContext context) =>
            {
                SetCulture(context, "en-US");
                return Error.NotFound("same", "raw").ToLocalizedProblemHttpResult(context, perCall, _ => 451);
            }).WithResultProblemDetailsLocalizer(endpoint);
            group.MapGet("/success", () => Result<int, string>.Success(42))
                .WithResultMapping<int, string>(_ => throw new InvalidOperationException("Success must not project."));
            group.MapGet("/unrelated", () => Results.Ok("plain")).WithResultMapping();
        }, configure: services =>
        {
            services.AddSingleton<IResultProblemDetailsLocalizer>(global);
            services.AddResultHttpPolicy(new ResultHttpPolicy(codeStatuses: [new("same", 418)]));
        });

        foreach (var (path, status, prefix) in new[]
        {
            ("/global", 418, "global"),
            ("/endpoint", 422, "endpoint"),
            ("/per-call", 451, "per-call"),
        })
        {
            var response = await app.InvokeAsync(path);
            Assert.Equal(status, response.Status);
            using var json = JsonDocument.Parse(response.Body);
            Assert.Equal("same", json.RootElement.GetProperty("code").GetString());
            Assert.Equal($"{prefix}:en-US:title", json.RootElement.GetProperty("title").GetString());
        }

        var success = await app.InvokeAsync("/success");
        Assert.Equal(200, success.Status);
        Assert.Equal("42", success.Body);
        var unrelated = await app.InvokeAsync("/unrelated");
        Assert.Equal(200, unrelated.Status);
        Assert.Equal("\"plain\"", unrelated.Body);
        Assert.Equal(1, projections);
        Assert.Empty(outer.ProblemCalls);
        Assert.Equal(418, Assert.Single(global.ProblemCalls).Status);
        Assert.Equal(422, Assert.Single(endpoint.ProblemCalls).Status);
        Assert.Equal(451, Assert.Single(perCall.ProblemCalls).Status);
    }

    /// <summary>GIVEN final mapped 5xx, the provider is bypassed and existing production redaction remains authoritative.</summary>
    [Fact]
    public async Task FinalServerStatus_ShouldNotResolveLocalizerOrExposeTranslatedDetail()
    {
        // Even resolving a registered localizer would fail; the final server path never needs it.
        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/server", () => Result.Failure(Error.NotFound("server", "diagnostic description")))
                .WithProblemDetailsPolicy().WithResultMapping();
            routes.MapGet("/direct", (HttpContext context) =>
                Error.Conflict("server", "diagnostic description")
                    .ToLocalizedProblemHttpResult(context, statusSelector: _ => 502)
                    .WithProblemDetailsPolicy(context));
        }, configure: services =>
        {
            services.AddSingleton<IResultProblemDetailsLocalizer>(_ =>
                throw new InvalidOperationException("Server path must not resolve the localizer."));
            services.AddResultHttpPolicy(new ResultHttpPolicy(codeStatuses: [new("server", 503)]));
        });

        foreach (var (path, status) in new[] { ("/server", 503), ("/direct", 502) })
        {
            var response = await app.InvokeAsync(path);
            using var json = JsonDocument.Parse(response.Body);
            Assert.Equal(status, response.Status);
            Assert.Equal("server", json.RootElement.GetProperty("code").GetString());
            Assert.Equal(status, json.RootElement.GetProperty("status").GetInt32());
            Assert.False(json.RootElement.TryGetProperty("detail", out _));
            Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("traceId").GetString()));
            Assert.DoesNotContain("diagnostic description", response.Body, StringComparison.Ordinal);
        }
    }

    /// <summary>GIVEN no configured provider, contextual failures and explicit validation retain the legacy response.</summary>
    [Fact]
    public async Task NoProvider_ShouldPreserveOriginalWireOutput()
    {
        var error = Error.Conflict("same", "public description");
        var validation = new ValidationErrors([new ValidationIssue("Name", "required", "required")]);
        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/mapped", () => Result.Failure(error)).WithResultMapping();
            routes.MapGet("/legacy", (HttpContext context) => error.ToProblemHttpResult(context.GetResultStatusSelector()));
            routes.MapGet("/validation", (HttpContext context) => validation.ToLocalizedProblemHttpResult(context));
            routes.MapGet("/legacy-validation", () => validation.ToProblemHttpResult());
        }, configure: services => services.AddResultHttpPolicy(new ResultHttpPolicy(codeStatuses: [new("same", 422)])));

        Assert.Equal(await app.InvokeAsync("/legacy"), await app.InvokeAsync("/mapped"));
        Assert.Equal(await app.InvokeAsync("/legacy-validation"), await app.InvokeAsync("/validation"));
    }

    /// <summary>GIVEN explicit validation projection, code-specific translations preserve paths, repeated issues and fallback.</summary>
    [Fact]
    public async Task Validation_ShouldLocalizeOnlyCodedIssuesWithoutChangingWireShape()
    {
        var localizer = new TestProblemLocalizer("validation");
        var errors = new ValidationErrors([
            new ValidationIssue("Rows[0].Quantity", "required", "required"),
            new ValidationIssue("Rows[0].Quantity", "unknown", "unknown"),
            new ValidationIssue("", "object-level", "required"),
            new ValidationIssue("Name", "uncoded"),
            new ValidationIssue("Rows[0].Quantity", "again", "required"),
        ]);
        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/localized", (HttpContext context) =>
            {
                SetCulture(context, "es-ES");
                return errors.ToLocalizedProblemHttpResult(context, localizer);
            });
            routes.MapGet("/legacy", () => errors.ToProblemHttpResult());
        });

        var localized = await app.InvokeAsync("/localized");
        var legacy = await app.InvokeAsync("/legacy");
        Assert.Equal(400, localized.Status);
        using var json = JsonDocument.Parse(localized.Body);
        using var baseline = JsonDocument.Parse(legacy.Body);
        var root = json.RootElement;
        Assert.Equal(baseline.RootElement.EnumerateObject().Select(property => property.Name),
            root.EnumerateObject().Select(property => property.Name));
        Assert.Equal(baseline.RootElement.GetProperty("title").GetString(), root.GetProperty("title").GetString());
        Assert.Equal(baseline.RootElement.TryGetProperty("type", out var baselineType),
            root.TryGetProperty("type", out var localizedType));
        if (baselineType.ValueKind != JsonValueKind.Undefined)
        {
            Assert.Equal(baselineType.GetString(), localizedType.GetString());
        }
        var fields = root.GetProperty("errors");
        Assert.Equal(new[] { "Rows[0].Quantity", "", "Name" }, fields.EnumerateObject().Select(property => property.Name));
        Assert.Equal(new[] { "validation:es-ES:required", "unknown", "validation:es-ES:required" },
            fields.GetProperty("Rows[0].Quantity").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal("validation:es-ES:required", fields.GetProperty("")[0].GetString());
        Assert.Equal("uncoded", fields.GetProperty("Name")[0].GetString());
        Assert.Equal(new[] { "required", "unknown", "required", "required" },
            localizer.ValidationCalls.Select(call => call.Code));
        Assert.All(localizer.ValidationCalls, call => Assert.Equal("es-ES", call.Culture));
        Assert.Empty(localizer.ProblemCalls);
        Assert.Equal(new[] { "required", "unknown", "object-level", "uncoded", "again" }, errors.Issues.Select(issue => issue.Message));
        Assert.Equal(new string?[] { "required", "unknown", "required", null, "required" }, errors.Issues.Select(issue => issue.Code));
    }

    /// <summary>GIVEN a real MVC endpoint, the localized failure adapters serialize the same problem contract.</summary>
    [Fact]
    public async Task Mvc_ShouldSerializeLocalizedErrorAndValidation()
    {
        var localizer = new TestProblemLocalizer("mvc");
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(LocalizationMvcController).Assembly);
        builder.Services.AddSingleton<IResultProblemDetailsLocalizer>(localizer);
        await using var app = builder.Build();
        app.MapControllers();

        var failure = await InvokeMvcAsync(app, "localization-mvc/error");
        Assert.Equal(404, failure.Status);
        using var failureJson = JsonDocument.Parse(failure.Body);
        Assert.Equal("mvc:es-ES:title", failureJson.RootElement.GetProperty("title").GetString());
        Assert.Equal("mvc:es-ES:detail", failureJson.RootElement.GetProperty("detail").GetString());
        Assert.Equal("missing", failureJson.RootElement.GetProperty("code").GetString());

        var validation = await InvokeMvcAsync(app, "localization-mvc/validation");
        Assert.Equal(400, validation.Status);
        using var validationJson = JsonDocument.Parse(validation.Body);
        Assert.Equal("mvc:es-ES:required", validationJson.RootElement.GetProperty("errors").GetProperty("Name")[0].GetString());
    }

    /// <summary>GIVEN a server status mapped in MVC, bypass even a throwing localizer factory and retain redaction.</summary>
    [Fact]
    public async Task MvcFinalServerStatus_ShouldBypassLocalizerAndRedact()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(LocalizationMvcController).Assembly);
        builder.Services.AddResultHttpPolicy(new ResultHttpPolicy(codeStatuses: [new("mvc-server", 503)]));
        builder.Services.AddSingleton<IResultProblemDetailsLocalizer>(_ =>
            throw new InvalidOperationException("Server path must not resolve the localizer."));
        await using var app = builder.Build();
        app.MapControllers();

        var response = await InvokeMvcAsync(app, "localization-mvc/redacted");
        using var json = JsonDocument.Parse(response.Body);
        Assert.Equal(503, response.Status);
        Assert.Equal(503, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("mvc-server", json.RootElement.GetProperty("code").GetString());
        Assert.False(json.RootElement.TryGetProperty("detail", out _));
        Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("diagnostic description", response.Body, StringComparison.Ordinal);
    }

    /// <summary>GIVEN a server-category error remapped to 4xx, localize safe text by the final status, not its raw message.</summary>
    [Fact]
    public void RemappedClientStatus_ShouldLocalizeByFinalStatus()
    {
        var localizer = new TestProblemLocalizer("client");
        var context = new DefaultHttpContext();
        SetCulture(context, "en-US");
        var error = Error.Failure("client", "raw server description");
        var result = error.ToLocalizedProblemActionResult(context, localizer, _ => 409);
        var problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.Equal(409, result.StatusCode);
        Assert.Equal(409, problem.Status);
        Assert.Equal("client", problem.Extensions["code"]);
        Assert.Equal("client:en-US:detail", problem.Detail);
        var supplied = Assert.Single(localizer.ProblemCalls);
        Assert.Equal(ErrorType.Failure, supplied.Type);
        Assert.Equal(409, supplied.Status);
    }

    /// <summary>GIVEN no opt-in localizer, MVC and explicit diagnostic server output retain existing conversions.</summary>
    [Fact]
    public void MvcNoProvider_ShouldKeepLegacyProblemAndServerDiagnosticPolicy()
    {
        var context = new DefaultHttpContext();
        var error = Error.Conflict("same", "public description");
        var expected = Assert.IsType<ObjectResult>(error.ToProblemActionResult());
        var actual = error.ToLocalizedProblemActionResult(context);
        Assert.Equal(expected.StatusCode, actual.StatusCode);
        Assert.Equivalent(expected.Value, actual.Value);

        var validation = new ValidationErrors([new ValidationIssue("Name", "required", "required")]);
        var expectedValidation = Assert.IsType<ObjectResult>(validation.ToProblemActionResult());
        var actualValidation = validation.ToLocalizedProblemActionResult(context);
        Assert.Equal(expectedValidation.StatusCode, actualValidation.StatusCode);
        Assert.Equivalent(expectedValidation.Value, actualValidation.Value);

        var localizer = new TestProblemLocalizer("ignored");
        var server = error.ToLocalizedProblemActionResult(context, localizer, _ => 503);
        server.WithProblemDetailsPolicy(context, includeServerErrorDetails: true);
        var problem = Assert.IsType<ProblemDetails>(server.Value);
        Assert.Equal("public description", problem.Detail);
        Assert.True(problem.Extensions.ContainsKey("traceId"));
        Assert.Empty(localizer.ProblemCalls);
    }

    /// <summary>GIVEN invalid programmer arguments, the new entry points reject them explicitly.</summary>
    [Fact]
    public void NullArguments_ShouldBeRejected()
    {
        var context = new DefaultHttpContext();
        var localizer = new TestProblemLocalizer("unused");
        var error = Error.NotFound("missing");
        var validation = new ValidationErrors([]);
        Assert.Throws<ArgumentNullException>(() => error.ToLocalizedProblemHttpResult(null!));
        Assert.Throws<ArgumentNullException>(() => error.ToLocalizedProblemActionResult(null!));
        Assert.Throws<ArgumentNullException>(() => validation.ToLocalizedProblemHttpResult(null!));
        Assert.Throws<ArgumentNullException>(() => validation.ToLocalizedProblemActionResult(null!));
        Assert.Throws<ArgumentNullException>(() => ((ValidationErrors)null!).ToLocalizedProblemHttpResult(context));
        Assert.Throws<ArgumentNullException>(() => ((ValidationErrors)null!).ToLocalizedProblemActionResult(context));
        Assert.Throws<ArgumentNullException>(() => ((RouteHandlerBuilder)null!).WithResultProblemDetailsLocalizer(localizer));
    }

    /// <summary>GIVEN provider exceptions or cancellation, neither is converted to a localized problem.</summary>
    [Fact]
    public void ProviderFaults_ShouldPropagateUnchanged()
    {
        var context = new DefaultHttpContext();
        SetCulture(context, "en-US");
        var fault = new InvalidOperationException("provider fault");
        var canceled = new OperationCanceledException(TestContext.Current.CancellationToken);

        var error = Error.NotFound("missing");
        Assert.Same(fault, Assert.Throws<InvalidOperationException>(() =>
            error.ToLocalizedProblemHttpResult(context, new ThrowingLocalizer(fault))));
        Assert.Same(canceled, Assert.Throws<OperationCanceledException>(() =>
            error.ToLocalizedProblemActionResult(context, new ThrowingLocalizer(canceled))));
        var validation = new ValidationErrors([new ValidationIssue("Name", "required", "required")]);
        Assert.Same(fault, Assert.Throws<InvalidOperationException>(() =>
            validation.ToLocalizedProblemActionResult(context, new ThrowingLocalizer(fault))));
        Assert.Same(canceled, Assert.Throws<OperationCanceledException>(() =>
            validation.ToLocalizedProblemHttpResult(context, new ThrowingLocalizer(canceled))));
    }

    /// <summary>GIVEN absent request localization feature, use the ambient UI culture read-only without mutating it.</summary>
    [Fact]
    public void MissingCultureFeature_ShouldUseCurrentUiCulture()
    {
        var context = new DefaultHttpContext();
        var original = CultureInfo.CurrentUICulture;
        var localizer = new TestProblemLocalizer("ambient");
        _ = Error.NotFound("same").ToLocalizedProblemActionResult(context, localizer);
        var call = Assert.Single(localizer.ProblemCalls);
        Assert.Equal(original.Name, call.Culture);
        Assert.True(call.IsReadOnly);
        Assert.Same(original, CultureInfo.CurrentUICulture);
    }

    internal static void SetCulture(HttpContext context, string culture)
        => context.Features.Set<IRequestCultureFeature>(
            new RequestCultureFeature(new RequestCulture(new CultureInfo("fr-FR"), new CultureInfo(culture)), null));

    private static async Task<EndpointResponse> InvokeMvcAsync(WebApplication app, string path)
    {
        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>().Single(candidate =>
                string.Equals(candidate.RoutePattern.RawText?.TrimStart('/'), path, StringComparison.Ordinal));
        var action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()!;
        await using var scope = app.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = "/" + path;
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
        return new EndpointResponse(context.Response.StatusCode,
            await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
    }

    private sealed class TestProblemLocalizer(string prefix) : IResultProblemDetailsLocalizer
    {
        internal ConcurrentQueue<(string Code, ErrorType Type, int Status, string Culture, bool IsReadOnly)> ProblemCalls { get; } = new();
        internal ConcurrentQueue<(string Code, string Culture)> ValidationCalls { get; } = new();

        public ResultProblemText LocalizeProblem(string code, ErrorType errorType, int statusCode, CultureInfo culture)
        {
            ProblemCalls.Enqueue((code, errorType, statusCode, culture.Name, culture.IsReadOnly));
            return culture.Name is "es-ES" or "en-US"
                ? new($"{prefix}:{culture.Name}:title", $"{prefix}:{culture.Name}:detail")
                : new(" ", null);
        }

        public string? LocalizeValidationMessage(string code, CultureInfo culture)
        {
            ValidationCalls.Enqueue((code, culture.Name));
            return code == "required" ? $"{prefix}:{culture.Name}:required" : null;
        }
    }

    private sealed class ThrowingLocalizer(Exception fault) : IResultProblemDetailsLocalizer
    {
        public ResultProblemText LocalizeProblem(string code, ErrorType errorType, int statusCode, CultureInfo culture) => throw fault;

        public string? LocalizeValidationMessage(string code, CultureInfo culture) => throw fault;
    }
}

/// <summary>Exercises the localized MVC adapter through actual controller routing and serialization.</summary>
[Route("localization-mvc")]
public sealed class LocalizationMvcController : ControllerBase
{
    /// <summary>Renders a localized typed action failure.</summary>
    [HttpGet("error")]
    public ActionResult<int> Error()
    {
        ProblemDetailsLocalizationTests.SetCulture(HttpContext, "es-ES");
        return ResulTus.Error.NotFound("missing", "raw").ToLocalizedProblemActionResult(HttpContext);
    }

    /// <summary>Renders a final mapped server failure under the existing production detail policy.</summary>
    [HttpGet("redacted")]
    public IActionResult Redacted() => ResulTus.Error.NotFound("mvc-server", "diagnostic description")
        .ToLocalizedProblemActionResult(HttpContext).WithProblemDetailsPolicy(HttpContext);

    /// <summary>Renders a localized structured validation failure.</summary>
    [HttpGet("validation")]
    public IActionResult Validation()
    {
        ProblemDetailsLocalizationTests.SetCulture(HttpContext, "es-ES");
        return new ValidationErrors([new ValidationIssue("Name", "required", "required")])
            .ToLocalizedProblemActionResult(HttpContext);
    }
}
