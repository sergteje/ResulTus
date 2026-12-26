// Copyright (c) ResulTus. All rights reserved.

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ResulTus.Validation;

namespace ResulTus.AspNetCore.Tests;

/// <summary>Exercises opt-in native response metadata on actual mapped Minimal API endpoints.</summary>
public class ResultEndpointMetadataTests
{
    /// <summary>Explicit success and error schemas describe only the responses requested.</summary>
    [Fact]
    public async Task DeclaredStatuses_ShouldDescribeActualCreatedAcceptedAndNoContentResults()
    {
        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/created", () => Result<int>.Success(7).ToCreatedHttpResult("/7"))
                .ProducesResult<int>(201, 400, 403, 404, 409);
            routes.MapGet("/accepted", () => Result<int>.Success(7).ToAcceptedHttpResult())
                .ProducesResult<int>(202, 503);
            routes.MapGet("/empty", () => Result.Success().ToNoContentHttpResult())
                .ProducesResult(204, 404);
        });

        var created = Metadata(app, "/created");
        created.Select(item => item.StatusCode).Order().Should().Equal(201, 400, 403, 404, 409);
        AssertMetadata(created, 201, typeof(int), "application/json");
        foreach (var statusCode in new[] { 400, 403, 404, 409 })
        {
            AssertMetadata(created, statusCode, typeof(ProblemDetails), "application/problem+json");
        }

        AssertMetadata(Metadata(app, "/accepted"), 202, typeof(int), "application/json");
        AssertMetadata(Metadata(app, "/accepted"), 503, typeof(ProblemDetails), "application/problem+json");
        AssertMetadata(Metadata(app, "/empty"), 204, typeof(void));
        AssertMetadata(Metadata(app, "/empty"), 404, typeof(ProblemDetails), "application/problem+json");

        (await app.InvokeAsync("/created")).Status.Should().Be(201);
        (await app.InvokeAsync("/accepted")).Status.Should().Be(202);
        (await app.InvokeAsync("/empty")).Status.Should().Be(204);
    }

    /// <summary>Existing native metadata wins, even when registered after the helper; duplicates do not accumulate.</summary>
    [Fact]
    public async Task NativeConventions_ShouldKeepExplicitSchemasAndSuppressDuplicateDefaults()
    {
        int[] errors = [400, 404, 404, 409];
        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/native", () => Result<int>.Failure(Error.NotFound("missing")).ToHttpResult())
                .Produces<string>(200, "text/plain")
                .ProducesResult<int>(200, errors)
                .ProducesResult<int>(200, 409)
                .ProducesValidationProblem()
                .ProducesProblem(404);
            errors[0] = 500;
        });

        var metadata = Metadata(app, "/native");
        metadata.Select(item => item.StatusCode).Order().Should().Equal(200, 400, 404, 409);
        AssertMetadata(metadata, 200, typeof(string), "text/plain");
        AssertMetadata(metadata, 400, typeof(HttpValidationProblemDetails), "application/problem+json");
        AssertMetadata(metadata, 404, typeof(ProblemDetails), "application/problem+json");
        AssertMetadata(metadata, 409, typeof(ProblemDetails), "application/problem+json");

        (await app.InvokeAsync("/native")).Status.Should().Be(404);

        // API Explorer is part of the existing framework reference; no OpenAPI-package dependency.
        var explorerBuilder = WebApplication.CreateSlimBuilder();
        explorerBuilder.Services.AddEndpointsApiExplorer();
        explorerBuilder.Services.AddSingleton<EndpointDataSource>(new DefaultEndpointDataSource(app.GetEndpoint("/native")));
        await using var explorerApp = explorerBuilder.Build();
        var descriptions = explorerApp.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>()
            .ApiDescriptionGroups.Items.SelectMany(group => group.Items);
        var responses = Assert.Single(descriptions).SupportedResponseTypes;
        responses.Select(response => response.StatusCode).Order().Should().Equal(200, 400, 404, 409);
        Assert.Single(responses.Where(response => response.StatusCode == 400)).Type
            .Should().Be(typeof(HttpValidationProblemDetails));
        Assert.Single(responses.Where(response => response.StatusCode == 200)).Type.Should().Be(typeof(string));
    }

    /// <summary>Validation metadata composes with the real Result validation conversion and does not change it.</summary>
    [Fact]
    public async Task ValidationAndUnannotatedEndpoints_ShouldKeepTheirExistingResponseBehavior()
    {
        var failure = Result<int, ValidationErrors>.Failure(new ValidationErrors(
            [new ValidationIssue("Name", "required")]));
        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/validation", () => failure.ToHttpResult())
                .ProducesResult<int>(200, 403)
                .ProducesValidationProblem();
            routes.MapGet("/original", () => failure.ToHttpResult());
        });

        AssertMetadata(Metadata(app, "/validation"), 200, typeof(int), "application/json");
        AssertMetadata(Metadata(app, "/validation"), 400, typeof(HttpValidationProblemDetails), "application/problem+json");
        AssertMetadata(Metadata(app, "/validation"), 403, typeof(ProblemDetails), "application/problem+json");
        Metadata(app, "/original").Should().NotContain(item => item.StatusCode == 403 || item.StatusCode == 400);
        var mapped = await app.InvokeAsync("/validation");
        var original = await app.InvokeAsync("/original");
        mapped.Status.Should().Be(400);
        mapped.Body.Should().Be(original.Body);
        mapped.Body.Should().Contain("errors").And.Contain("required");
    }

    /// <summary>Invalid configuration is rejected before attaching a convention to the route.</summary>
    [Fact]
    public async Task InvalidStatusArguments_ShouldFailWithoutPartialMetadata()
    {
        await using var app = MappedApp.Create(routes =>
        {
            var route = routes.MapGet("/invalid", () => Result.Success().ToHttpResult());
            Action guard = () => route.ProducesResult(302, 404);
            guard.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("successStatusCode");
            Action invalidBody = () => route.ProducesResult<int>(204, 404);
            invalidBody.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("successStatusCode");
            Action invalidReset = () => route.ProducesResult<int>(205, 404);
            invalidReset.Should().Throw<ArgumentOutOfRangeException>();
            Action invalidProblem = () => route.ProducesResult(200, 404, 302);
            invalidProblem.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("problemStatusCodes");
            Action missingProblems = () => route.ProducesResult<int>(200, null!);
            missingProblems.Should().Throw<ArgumentNullException>();
            Action missingRoute = () => ResultEndpointMetadataExtensions.ProducesResult(null!, 200);
            missingRoute.Should().Throw<ArgumentNullException>();
        });

        Metadata(app, "/invalid").Should().NotContain(item => item.StatusCode == 404);
    }

    private static IProducesResponseTypeMetadata[] Metadata(MappedApp app, string path)
        => app.GetEndpoint(path).Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>().ToArray();

    private static void AssertMetadata(
        IProducesResponseTypeMetadata[] metadata,
        int statusCode,
        Type type,
        params string[] contentTypes)
    {
        var response = Assert.Single(metadata.Where(item => item.StatusCode == statusCode));
        response.Type.Should().Be(type);
        response.ContentTypes.Should().Equal(contentTypes);
    }
}
