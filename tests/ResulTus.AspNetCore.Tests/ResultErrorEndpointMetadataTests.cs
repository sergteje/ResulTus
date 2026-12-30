// Copyright (c) ResulTus. All rights reserved.

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using ResulTus.SourceGenerators;

namespace ResulTus.AspNetCore.Tests;

/// <summary>Generated catalog declarations are opt-in, immutable and do not change conversions.</summary>
public class ResultErrorEndpointMetadataTests
{
    /// <summary>Endpoint policy wins before global and default; codes are sorted and deduplicated.</summary>
    [Fact]
    public async Task SelectedCatalog_ShouldFollowContextualPolicyAndFreezeInput()
    {
        var selected = CatalogFixture.ErrorCatalog.Entries.Where(item => item.Code != "UNSELECTED")
            .Select(item => (item.Code, item.Type)).Reverse().ToArray();
        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/catalog", () => Result<int>.Failure(CatalogFixture.MissingA()))
                .WithResultMapping<int>()
                .ProducesResult<int>(200)
                .ProducesResultErrors(selected)
                .ProducesResultErrors([("MISSING_A", ErrorType.NotFound)])
                .WithResultHttpPolicy(new ResultHttpPolicy(typeStatuses: [new(ErrorType.NotFound, 422)]));
            selected[0] = ("MUTATED", ErrorType.Unauthorized);
        }, configure: services => services.AddResultHttpPolicy(new ResultHttpPolicy(
            codeStatuses: [new("MISSING_A", 418)], typeStatuses: [new(ErrorType.Timeout, 503)])));

        var metadata = ErrorMetadata(app, "/catalog");
        metadata.Select(item => item.StatusCode).Should().Equal(409, 422, 503);
        metadata[0].ErrorCodes.Should().Equal("CONFLICT");
        metadata[1].ErrorCodes.Should().Equal("MISSING_A", "MISSING_B");
        metadata[2].ErrorCodes.Should().Equal("SLOW");
        Assert.IsAssignableFrom<IList<string>>(metadata[1].ErrorCodes).IsReadOnly.Should().BeTrue();
        Action mutation = () => Assert.IsAssignableFrom<IList<string>>(metadata[1].ErrorCodes)[0] = "MUTATED";
        mutation.Should().Throw<NotSupportedException>();
        var responses = app.GetEndpoint("/catalog").Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>();
        responses.Select(response => response.StatusCode).Order().Should().Equal(200, 409, 422, 503);
        foreach (var response in responses.Where(response => response.StatusCode >= 400))
        {
            response.Type.Should().Be(typeof(ProblemDetails));
            response.ContentTypes.Should().Equal("application/problem+json");
        }

        var actual = await app.InvokeAsync("/catalog");
        actual.Status.Should().Be(422);
        actual.Body.Should().Contain("MISSING_A");
    }

    /// <summary>Native, manual and existing Result status declarations take precedence in either order.</summary>
    [Fact]
    public async Task ExplicitResponses_ShouldKeepTheirSchemasAndSuppressCatalogCodes()
    {
        (string, ErrorType)[] selected = [("MISSING_A", ErrorType.NotFound), ("INVALID", ErrorType.Validation)];
        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/before", () => Result<int>.Success(1).ToHttpResult())
                .Produces<string>(404, "text/plain").ProducesValidationProblem()
                .ProducesResultErrors(selected);
            routes.MapGet("/after", () => Result<int>.Success(1).ToHttpResult())
                .ProducesResultErrors(selected)
                .Produces<string>(404, "text/plain").ProducesValidationProblem();
            routes.MapGet("/result-before", () => Result<int>.Success(1).ToHttpResult())
                .ProducesResult<int>(200, 400, 404).ProducesResultErrors(selected);
            routes.MapGet("/result-after", () => Result<int>.Success(1).ToHttpResult())
                .ProducesResultErrors(selected).ProducesResult<int>(200, 400, 404);
            routes.MapGet("/attribute", () => Result<int>.Success(1).ToHttpResult())
                .WithMetadata(new ProducesResponseTypeAttribute(typeof(string), 404))
                .ProducesResultErrors([("MISSING_A", ErrorType.NotFound)]);
        });

        foreach (var path in new[] { "/before", "/after", "/result-before", "/result-after", "/attribute" })
        {
            ErrorMetadata(app, path).Should().BeEmpty();
        }

        foreach (var path in new[] { "/before", "/after" })
        {
            var responses = app.GetEndpoint(path).Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>();
            Assert.Single(responses, response => response.StatusCode == 404).Type.Should().Be(typeof(string));
            Assert.Single(responses, response => response.StatusCode == 400).Type
                .Should().Be(typeof(HttpValidationProblemDetails));
        }

        foreach (var path in new[] { "/result-before", "/result-after" })
        {
            app.GetEndpoint(path).Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Select(response => response.StatusCode).Order().Should().Equal(200, 400, 404);
        }
    }

    /// <summary>Invalid input or conflicting categories cannot leave partial declarations.</summary>
    [Fact]
    public async Task InvalidSelections_ShouldFailBeforeAttachingMetadata()
    {
        await using var app = MappedApp.Create(routes =>
        {
            var route = routes.MapGet("/invalid", () => Result.Success().ToHttpResult());
            Action nullRoute = () => ResultErrorEndpointMetadataExtensions.ProducesResultErrors(null!, []);
            nullRoute.Should().Throw<ArgumentNullException>();
            Action nullSelection = () => route.ProducesResultErrors(null!);
            nullSelection.Should().Throw<ArgumentNullException>();
            Action blankCode = () => route.ProducesResultErrors([("A", ErrorType.Conflict), (" ", ErrorType.NotFound)]);
            blankCode.Should().Throw<ArgumentException>();
            Action noType = () => route.ProducesResultErrors([("A", ErrorType.None)]);
            noType.Should().Throw<ArgumentException>();
            Action invalidType = () => route.ProducesResultErrors([("A", (ErrorType)255)]);
            invalidType.Should().Throw<ArgumentException>();
            Action conflict = () => route.ProducesResultErrors([("A", ErrorType.NotFound), ("A", ErrorType.Conflict)]);
            conflict.Should().Throw<ArgumentException>();
            route.ProducesResultErrors([]);
        });
        ErrorMetadata(app, "/invalid").Should().BeEmpty();
        app.GetEndpoint("/invalid").Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Should().NotContain(response => response.StatusCode >= 400);
    }

    /// <summary>Conflicting declarations from different catalog selections are rejected at endpoint construction.</summary>
    [Fact]
    public async Task ConflictingSelections_ShouldFailAcrossCalls()
    {
        await using var app = MappedApp.Create(routes =>
            routes.MapGet("/conflict", () => Result.Success().ToHttpResult())
                .ProducesResultErrors([("A", ErrorType.Conflict)])
                .ProducesResultErrors([("a", ErrorType.Conflict), ("A", ErrorType.NotFound)]));
        Action build = () => app.GetEndpoint("/conflict");
        build.Should().Throw<ArgumentException>();
    }

    private static ResultErrorResponseMetadata[] ErrorMetadata(MappedApp app, string path)
        => app.GetEndpoint(path).Metadata.GetOrderedMetadata<ResultErrorResponseMetadata>().ToArray();
}

// A real source-generated catalog: message templates are present in factories but never selected.
[ResultErrors, GenerateErrorCatalog]
internal static partial class CatalogFixture
{
    [ErrorFactory("MISSING_A", ErrorType.NotFound, "PRIVATE_TEMPLATE_A")]
    public static partial Error MissingA();

    [ErrorFactory("MISSING_B", ErrorType.NotFound, "PRIVATE_TEMPLATE_B")]
    public static partial Error MissingB();

    [ErrorFactory("CONFLICT", ErrorType.Conflict, "PRIVATE_TEMPLATE_CONFLICT")]
    public static partial Error Conflict();

    [ErrorFactory("SLOW", ErrorType.Timeout, "PRIVATE_TEMPLATE_SLOW")]
    public static partial Error Slow();

    [ErrorFactory("UNSELECTED", ErrorType.Forbidden, "PRIVATE_TEMPLATE_UNSELECTED")]
    public static partial Error Unselected();
}
