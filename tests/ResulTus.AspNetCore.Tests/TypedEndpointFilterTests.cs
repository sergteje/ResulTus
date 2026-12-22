// Copyright (c) ResulTus. All rights reserved.

using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace ResulTus.AspNetCore.Tests;

/// <summary>
/// Tests for the typed endpoint filter and its registration, proving it converts its own closed
/// result type with the explicit error projector and leaves every other value untouched.
/// </summary>
public class TypedEndpointFilterTests
{
    private static readonly AppError Missing = new("missing", "not there");

    private static Error Project(AppError error) => error.ToError();

    /// <summary>
    /// GIVEN a handler that returns a successful <see cref="Result{TSuccess,TError}"/>
    /// WHEN the typed filter converts it and the result is executed
    /// THEN the response MUST be exactly the one the direct typed <c>ToHttpResult()</c> call
    /// produces.
    /// </summary>
    [Fact]
    public async Task TypedFilter_Success_ShouldMatchDirectToHttpResult()
    {
        var result = Result<int, AppError>.Success(42);
        var filter = new ResultEndpointFilter<int, AppError>(Project);

        var converted = await FilterAsync(filter, result);

        var throughFilter = await HttpResponseProbe.ExecuteAsync(converted.Should().BeAssignableTo<IResult>().Which);
        var direct = await HttpResponseProbe.ExecuteAsync(result.ToHttpResult(Project));
        throughFilter.Response.StatusCode.Should().Be(direct.Response.StatusCode);
        (await ReadBodyAsync(throughFilter)).Should().Be(await ReadBodyAsync(direct));
    }

    /// <summary>
    /// GIVEN a handler that returns a failed <see cref="Result{TSuccess,TError}"/>
    /// WHEN the typed filter converts it and the result is executed
    /// THEN the response MUST be exactly the one the direct typed <c>ToHttpResult()</c> call
    /// produces, including the projected ProblemDetails.
    /// </summary>
    [Fact]
    public async Task TypedFilter_Failure_ShouldMatchDirectToHttpResult()
    {
        var result = Result<int, AppError>.Failure(Missing);
        var filter = new ResultEndpointFilter<int, AppError>(Project);

        var converted = await FilterAsync(filter, result);

        var throughFilter = await HttpResponseProbe.ExecuteAsync(converted.Should().BeAssignableTo<IResult>().Which);
        var direct = await HttpResponseProbe.ExecuteAsync(result.ToHttpResult(Project));
        throughFilter.Response.StatusCode.Should().Be(404);
        throughFilter.Response.StatusCode.Should().Be(direct.Response.StatusCode);
        (await ReadBodyAsync(throughFilter)).Should().Be(await ReadBodyAsync(direct));
    }

    /// <summary>
    /// GIVEN a value that is not the filter's closed typed result
    /// WHEN the typed filter sees it
    /// THEN it MUST come back as the very same instance, unconverted, and MUST NOT invoke the
    /// error projector.
    /// </summary>
    [Fact]
    public async Task TypedFilter_OtherValues_ShouldPassThroughUntouched()
    {
        var calls = 0;
        var filter = new ResultEndpointFilter<int, AppError>(error =>
        {
            calls++;
            return error.ToError();
        });

        object unit = Result.Success();
        object generic = Result<int>.Success(42);
        object otherSuccess = Result<string, AppError>.Success("other");
        object otherError = Result<int, OtherError>.Success(42);
        object dto = new Product("widget");
        object text = "plain";
        object endpointResult = Results.Ok("ok");

        (await FilterAsync(filter, unit)).Should().BeSameAs(unit);
        (await FilterAsync(filter, generic)).Should().BeSameAs(generic);
        (await FilterAsync(filter, otherSuccess)).Should().BeSameAs(otherSuccess);
        (await FilterAsync(filter, otherError)).Should().BeSameAs(otherError);
        (await FilterAsync(filter, dto)).Should().BeSameAs(dto);
        (await FilterAsync(filter, text)).Should().BeSameAs(text);
        (await FilterAsync(filter, endpointResult)).Should().BeSameAs(endpointResult);
        (await FilterAsync(filter, null)).Should().BeNull();
        calls.Should().Be(0);
    }

    /// <summary>
    /// GIVEN null arguments
    /// WHEN the typed filter is constructed or invoked
    /// THEN it MUST throw <see cref="ArgumentNullException"/> naming the null argument.
    /// </summary>
    [Fact]
    public async Task TypedFilter_WithNullArguments_ShouldThrowArgumentNullException()
    {
        Action nullSelector = () => new ResultEndpointFilter<int, AppError>(null!);
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");

        var filter = new ResultEndpointFilter<int, AppError>(Project);
        var context = new DefaultEndpointFilterInvocationContext(new DefaultHttpContext(), []);

        var nullContext = () => filter.InvokeAsync(null!, _ => ValueTask.FromResult<object?>(null)).AsTask();
        var nullNext = () => filter.InvokeAsync(context, null!).AsTask();

        await nullContext.Should().ThrowAsync<ArgumentNullException>().WithParameterName("context");
        await nullNext.Should().ThrowAsync<ArgumentNullException>().WithParameterName("next");
    }

    /// <summary>
    /// GIVEN no route builder or no error projector
    /// WHEN the typed registration is called
    /// THEN it MUST throw <see cref="ArgumentNullException"/> naming the null argument.
    /// </summary>
    [Fact]
    public async Task WithResultMappingTyped_WithNullArguments_ShouldThrowArgumentNullException()
    {
        RouteHandlerBuilder? builder = null;
        var registerWithoutBuilder = () => builder!.WithResultMapping<int, AppError>(Project);
        registerWithoutBuilder.Should().Throw<ArgumentNullException>().WithParameterName("builder");

        RouteHandlerBuilder? routeBuilder = null;
        await using var app = MappedApp.Create(routes =>
            routeBuilder = routes.MapGet("/typed", () => Result<int, AppError>.Success(1)));

        Action registerWithoutSelector = () => routeBuilder!.WithResultMapping<int, AppError>(null!);
        registerWithoutSelector.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
    }

    /// <summary>
    /// GIVEN a handler that returns a successful typed result
    /// WHEN the route is mapped with <c>WithResultMapping&lt;TSuccess, TError&gt;(errorSelector)</c>
    /// and invoked
    /// THEN the response MUST match the direct typed conversion in the same application.
    /// </summary>
    [Fact]
    public async Task MappedTypedEndpoint_Success_ShouldMatchDirectToHttpResult()
    {
        await using var app = MappedApp.Create(routes =>
            routes.MapGet("/typed", () => Result<int, AppError>.Success(7))
                .WithResultMapping<int, AppError>(Project));

        var mapped = await app.InvokeAsync("/typed");
        var direct = await app.ExecuteAsync(Result<int, AppError>.Success(7).ToHttpResult(Project));

        mapped.Status.Should().Be(200);
        mapped.Status.Should().Be(direct.Status);
        mapped.Body.Should().Be(direct.Body);
    }

    /// <summary>
    /// GIVEN a handler that returns a failed typed result
    /// WHEN the route is mapped with <c>WithResultMapping&lt;TSuccess, TError&gt;(errorSelector)</c>
    /// and invoked
    /// THEN the response MUST be the projected ProblemDetails, matching the direct typed
    /// conversion in the same application.
    /// </summary>
    [Fact]
    public async Task MappedTypedEndpoint_Failure_ShouldMatchDirectToHttpResult()
    {
        await using var app = MappedApp.Create(routes =>
            routes.MapGet("/typed", () => Result<int, AppError>.Failure(Missing))
                .WithResultMapping<int, AppError>(Project));

        var mapped = await app.InvokeAsync("/typed");
        var direct = await app.ExecuteAsync(Result<int, AppError>.Failure(Missing).ToHttpResult(Project));

        mapped.Status.Should().Be(404);
        mapped.Status.Should().Be(direct.Status);
        mapped.Body.Should().Be(direct.Body);
    }

    private static async Task<object?> FilterAsync(IEndpointFilter filter, object? handlerReturn)
    {
        var context = new DefaultEndpointFilterInvocationContext(new DefaultHttpContext(), []);

        return await filter.InvokeAsync(context, _ => ValueTask.FromResult(handlerReturn));
    }

    private static async Task<string> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }
}

/// <summary>A distinct typed error used to prove the filter only converts its own closed error type.</summary>
/// <param name="Code">The error code.</param>
internal sealed record OtherError(string Code);
