// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ResulTus.AspNetCore.Tests;

/// <summary>Response-detail policy preserves compatibility and protects server error details.</summary>
public class ProblemDetailsPolicyTests
{
    /// <summary>GIVEN a status and policy, WHEN writing the response, THEN only server details are redacted.</summary>
    [Theory]
    [InlineData(500, false, false)]
    [InlineData(504, false, false)]
    [InlineData(599, false, false)]
    [InlineData(500, true, true)]
    [InlineData(400, false, true)]
    [InlineData(499, false, true)]
    public async Task MinimalProblem_ShouldRedactOnlyServerDetails(int status, bool diagnostic, bool hasDetail)
    {
        // Given a server or client error and an explicit correlation identifier.
        var request = new DefaultHttpContext { TraceIdentifier = "request-123" };
        var expectedTraceId = Activity.Current?.Id ?? request.TraceIdentifier;
        var original = Result.Failure(Error.NotFound("problem", "internal message")).ToHttpResult(_ => status);

        // When the policy is applied and the response is executed.
        var context = await HttpResponseProbe.ExecuteAsync(original.WithProblemDetailsPolicy(request, diagnostic));
        using var body = await HttpResponseProbe.ReadJsonAsync(context);

        // Then the selected status and code are unchanged; only 5xx details can be omitted.
        context.Response.StatusCode.Should().Be(status);
        body.RootElement.GetProperty("code").GetString().Should().Be("problem");
        body.RootElement.TryGetProperty("detail", out var detail).Should().Be(hasDetail);
        if (hasDetail)
        {
            detail.GetString().Should().Be("internal message");
        }

        if (status >= 500)
        {
            body.RootElement.GetProperty("traceId").GetString().Should().Be(expectedTraceId);
        }
        else
        {
            body.RootElement.TryGetProperty("traceId", out _).Should().BeFalse();
        }
    }

    /// <summary>GIVEN both MVC tiers, WHEN applying the policy, THEN the response is preserved.</summary>
    [Theory]
    [InlineData(500, false, false)]
    [InlineData(503, true, true)]
    [InlineData(422, false, true)]
    public void MvcUnitAndTypedProblems_ShouldRespectPolicy(int status, bool diagnostic, bool hasDetail)
    {
        // Given both MVC conversion tiers with the same mapped error.
        var request = new DefaultHttpContext { TraceIdentifier = "request-456" };
        using var activity = new Activity("mvc-request").Start();
        var error = Error.NotFound("missing", "internal message");
        var unit = Result.Failure(error).ToActionResult(_ => status);
        var typed = Result<int>.Failure(error).ToCreatedActionResult("/items/1", _ => status);

        // When applying the policy.
        var unitResponse = unit.WithProblemDetailsPolicy(request, diagnostic);
        var typedResponse = typed.WithProblemDetailsPolicy(request, diagnostic);

        // Then the same response is retained, with a redacted or preserved document.
        unitResponse.Should().BeSameAs(unit);
        typedResponse.Should().BeSameAs(typed);
        foreach (var result in new[] { unitResponse, typedResponse.Result! })
        {
            var obj = result.Should().BeOfType<ObjectResult>().Subject;
            var problem = obj.Value.Should().BeOfType<ProblemDetails>().Subject;
            obj.StatusCode.Should().Be(status);
            problem.Detail.Should().Be(hasDetail ? "internal message" : null);
            problem.Extensions["code"].Should().Be("missing");
            if (status >= 500)
            {
                problem.Extensions["traceId"].Should().Be(activity.Id);
            }
            else
            {
                problem.Extensions.Should().NotContainKey("traceId");
            }
        }
    }

    /// <summary>GIVEN a mapped route, WHEN the filter runs, THEN the policy applies after conversion.</summary>
    [Fact]
    public async Task RoutePolicy_ShouldApplyToMappedResultAndLeaveOtherValuesUntouched()
    {
        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/problem", () => Result.Failure(Error.Failure("missing", "secret")))
                .WithProblemDetailsPolicy().WithResultMapping();
            routes.MapGet("/server", () => Result.Failure(Error.NotFound("missing", "secret")).ToHttpResult(_ => 500))
                .WithProblemDetailsPolicy();
            routes.MapGet("/raw", () => "ok").WithProblemDetailsPolicy();
        });

        var mapped = await app.InvokeAsync("/problem");
        using var mappedJson = JsonDocument.Parse(mapped.Body);
        mapped.Status.Should().Be(500);
        mappedJson.RootElement.TryGetProperty("detail", out _).Should().BeFalse();

        var server = await app.InvokeAsync("/server");
        using var serverJson = JsonDocument.Parse(server.Body);
        server.Status.Should().Be(500);
        serverJson.RootElement.TryGetProperty("detail", out _).Should().BeFalse();

        (await app.InvokeAsync("/raw")).Body.Should().Be("ok");
    }

    /// <summary>GIVEN an active request activity, WHEN writing a server problem, THEN the response correlates with the activity.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RoutePolicy_ShouldUseActivityIdWithOrWithoutDefaultProblemDetailsWriter(bool addProblemDetails)
    {
        // Given a route and an active activity used by request logging.
        await using var app = MappedApp.Create(routes =>
        {
            routes.MapGet("/problem", () => Result.Failure(Error.Failure("failure", "secret")))
                .WithProblemDetailsPolicy().WithResultMapping();
        }, addProblemDetails);
        using var activity = new Activity("problem-details-request").Start();

        // When the real endpoint pipeline writes the response, with or without AddProblemDetails.
        var response = await app.InvokeAsync("/problem");
        using var body = JsonDocument.Parse(response.Body);

        // Then the response retains the correlation ID, status and code, and redacts its detail.
        response.Status.Should().Be(500);
        body.RootElement.GetProperty("traceId").GetString().Should().Be(activity.Id);
        body.RootElement.GetProperty("code").GetString().Should().Be("failure");
        body.RootElement.TryGetProperty("detail", out _).Should().BeFalse();
    }

    /// <summary>GIVEN no opt-in or a success, WHEN converting, THEN the original behavior remains.</summary>
    [Fact]
    public async Task UnconfiguredAndSuccessResponses_ShouldRemainUnchanged()
    {
        var request = new DefaultHttpContext();
        var error = Error.NotFound("missing", "legacy");
        var context = await HttpResponseProbe.ExecuteAsync(Result.Failure(error).ToHttpResult(_ => 500));
        using var body = await HttpResponseProbe.ReadJsonAsync(context);
        body.RootElement.GetProperty("detail").GetString().Should().Be("legacy");

        var minimal = Result<int>.Success(42).ToHttpResult();
        minimal.WithProblemDetailsPolicy(request).Should().BeSameAs(minimal);
        var mvc = Result<int>.Success(42).ToActionResult();
        mvc.WithProblemDetailsPolicy(request).Value.Should().Be(42);
        var unit = Result.Success().ToActionResult();
        unit.WithProblemDetailsPolicy(request).Should().BeSameAs(unit);
    }
}
