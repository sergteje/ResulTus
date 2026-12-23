// Copyright (c) ResulTus. All rights reserved.

using Microsoft.AspNetCore.Mvc;

namespace ResulTus.AspNetCore.Tests;

/// <summary>
/// Tests for the named success-shape helpers (204, 201 with Location, 202) and the ProblemDetails
/// error-branch helpers, for both Minimal APIs and MVC.
/// </summary>
public class SuccessShapeTests
{
    private static readonly AppError Missing = new("missing", "not there");

    private static Error Project(AppError error) => error.ToError();

    /// <summary>
    /// GIVEN a unit result
    /// WHEN <c>ToNoContentHttpResult</c> converts it
    /// THEN success MUST be <c>204</c> with an empty body and failure MUST render the mapped
    /// ProblemDetails, with the custom selector winning when supplied.
    /// </summary>
    [Fact]
    public async Task ToNoContentHttpResult_ShouldReturn204AndMapFailure()
    {
        var success = await HttpResponseProbe.ExecuteAsync(Result.Success().ToNoContentHttpResult());
        success.Response.StatusCode.Should().Be(204);
        success.Response.Body.Length.Should().Be(0);

        var failure = await HttpResponseProbe.ExecuteAsync(
            Result.Failure(Missing.ToError()).ToNoContentHttpResult());
        using (var body = await HttpResponseProbe.ReadJsonAsync(failure))
        {
            failure.Response.StatusCode.Should().Be(404);
            body.RootElement.GetProperty("code").GetString().Should().Be("missing");
        }

        var observed = default(Error);
        var selected = await HttpResponseProbe.ExecuteAsync(
            Result.Failure(Missing.ToError()).ToNoContentHttpResult(error =>
            {
                observed = error;
                return 418;
            }));
        selected.Response.StatusCode.Should().Be(418);
        observed.Should().Be(Missing.ToError());

        Action nullSelector = () => Result.Success().ToNoContentHttpResult(null!);
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN a generic result
    /// WHEN <c>ToCreatedHttpResult</c> converts it
    /// THEN success MUST be <c>201</c> with the Location header and the value body, and failure
    /// MUST map through the default or custom selector.
    /// </summary>
    [Fact]
    public async Task ToCreatedHttpResult_Generic_ShouldReturn201WithLocationAndMapFailure()
    {
        var context = await HttpResponseProbe.ExecuteAsync(
            Result<int>.Success(7).ToCreatedHttpResult("/items/7"));
        using (var body = await HttpResponseProbe.ReadJsonAsync(context))
        {
            context.Response.StatusCode.Should().Be(201);
            context.Response.Headers.Location.ToString().Should().Be("/items/7");
            body.RootElement.GetInt32().Should().Be(7);
        }

        var withSelector = await HttpResponseProbe.ExecuteAsync(
            Result<int>.Success(7).ToCreatedHttpResult("/items/7", _ => throw new InvalidOperationException("selector must not run")));
        withSelector.Response.StatusCode.Should().Be(201);

        var failure = await HttpResponseProbe.ExecuteAsync(
            Result<int>.Failure(Missing.ToError()).ToCreatedHttpResult("/items/7"));
        using (var body = await HttpResponseProbe.ReadJsonAsync(failure))
        {
            failure.Response.StatusCode.Should().Be(404);
            body.RootElement.GetProperty("code").GetString().Should().Be("missing");
        }

        var selected = await HttpResponseProbe.ExecuteAsync(
            Result<int>.Failure(Missing.ToError()).ToCreatedHttpResult("/items/7", _ => 422));
        selected.Response.StatusCode.Should().Be(422);

        Action nullLocation = () => Result<int>.Success(7).ToCreatedHttpResult((string)null!);
        Action nullLocationWithSelector = () => Result<int>.Success(7).ToCreatedHttpResult((string)null!, _ => 404);
        Action nullSelector = () => Result<int>.Success(7).ToCreatedHttpResult("/items/7", (Func<Error, int>)null!);
        nullLocation.Should().Throw<ArgumentNullException>().WithParameterName("location");
        nullLocationWithSelector.Should().Throw<ArgumentNullException>().WithParameterName("location");
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN a typed result
    /// WHEN <c>ToCreatedHttpResult</c> converts it
    /// THEN success MUST be <c>201</c> without invoking the projector and failure MUST project the
    /// typed error through the default or custom mapping.
    /// </summary>
    [Fact]
    public async Task ToCreatedHttpResult_Typed_ShouldReturn201AndProjectFailure()
    {
        var calls = 0;
        var context = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Success(7).ToCreatedHttpResult("/items/7", error =>
            {
                calls++;
                return error.ToError();
            }));
        using (var body = await HttpResponseProbe.ReadJsonAsync(context))
        {
            context.Response.StatusCode.Should().Be(201);
            context.Response.Headers.Location.ToString().Should().Be("/items/7");
            body.RootElement.GetInt32().Should().Be(7);
        }

        calls.Should().Be(0);

        var withSelector = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Success(7).ToCreatedHttpResult(
                "/items/7",
                _ => throw new InvalidOperationException("projector must not run"),
                (Func<Error, int>)(_ => throw new InvalidOperationException("selector must not run"))));
        withSelector.Response.StatusCode.Should().Be(201);

        var observed = default(Error);
        var failure = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Failure(Missing).ToCreatedHttpResult("/items/7", error =>
            {
                observed = error.ToError();
                return observed;
            }));
        using (var body = await HttpResponseProbe.ReadJsonAsync(failure))
        {
            failure.Response.StatusCode.Should().Be(404);
            body.RootElement.GetProperty("code").GetString().Should().Be("missing");
        }

        observed.Should().Be(Missing.ToError());

        var selected = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Failure(Missing).ToCreatedHttpResult(
                "/items/7",
                Project,
                error =>
                {
                    observed = error;
                    return 422;
                }));
        selected.Response.StatusCode.Should().Be(422);

        Action nullLocation = () => Result<int, AppError>.Success(7).ToCreatedHttpResult((string)null!, Project);
        Action nullLocationWithSelector = () =>
            Result<int, AppError>.Success(7).ToCreatedHttpResult((string)null!, Project, _ => 404);
        Action nullError = () =>
            Result<int, AppError>.Success(7).ToCreatedHttpResult("/items/7", (Func<AppError, Error>)null!);
        Action nullErrorWithSelector = () =>
            Result<int, AppError>.Success(7).ToCreatedHttpResult("/items/7", (Func<AppError, Error>)null!, _ => 404);
        Action nullSelector = () =>
            Result<int, AppError>.Success(7).ToCreatedHttpResult("/items/7", Project, (Func<Error, int>)null!);

        nullLocation.Should().Throw<ArgumentNullException>().WithParameterName("location");
        nullLocationWithSelector.Should().Throw<ArgumentNullException>().WithParameterName("location");
        nullError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullErrorWithSelector.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN a generic result
    /// WHEN <c>ToAcceptedHttpResult</c> converts it
    /// THEN success MUST be <c>202</c> carrying the value and failure MUST map through the default
    /// or custom selector.
    /// </summary>
    [Fact]
    public async Task ToAcceptedHttpResult_Generic_ShouldReturn202AndMapFailure()
    {
        var context = await HttpResponseProbe.ExecuteAsync(
            Result<string>.Success("job").ToAcceptedHttpResult());
        using (var body = await HttpResponseProbe.ReadJsonAsync(context))
        {
            context.Response.StatusCode.Should().Be(202);
            body.RootElement.GetString().Should().Be("job");
        }

        var withSelector = await HttpResponseProbe.ExecuteAsync(
            Result<string>.Success("job").ToAcceptedHttpResult(_ => throw new InvalidOperationException("selector must not run")));
        withSelector.Response.StatusCode.Should().Be(202);

        var failure = await HttpResponseProbe.ExecuteAsync(
            Result<string>.Failure(Missing.ToError()).ToAcceptedHttpResult());
        using (var body = await HttpResponseProbe.ReadJsonAsync(failure))
        {
            failure.Response.StatusCode.Should().Be(404);
            body.RootElement.GetProperty("code").GetString().Should().Be("missing");
        }

        var selected = await HttpResponseProbe.ExecuteAsync(
            Result<string>.Failure(Missing.ToError()).ToAcceptedHttpResult(_ => 422));
        selected.Response.StatusCode.Should().Be(422);

        Action nullSelector = () => Result<string>.Success("job").ToAcceptedHttpResult((Func<Error, int>)null!);
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN a typed result
    /// WHEN <c>ToAcceptedHttpResult</c> converts it
    /// THEN success MUST be <c>202</c> without invoking the projector and failure MUST project the
    /// typed error through the default or custom mapping.
    /// </summary>
    [Fact]
    public async Task ToAcceptedHttpResult_Typed_ShouldReturn202AndProjectFailure()
    {
        var calls = 0;
        var context = await HttpResponseProbe.ExecuteAsync(
            Result<string, AppError>.Success("job").ToAcceptedHttpResult(error =>
            {
                calls++;
                return error.ToError();
            }));
        using (var body = await HttpResponseProbe.ReadJsonAsync(context))
        {
            context.Response.StatusCode.Should().Be(202);
            body.RootElement.GetString().Should().Be("job");
        }

        calls.Should().Be(0);

        var withSelector = await HttpResponseProbe.ExecuteAsync(
            Result<string, AppError>.Success("job").ToAcceptedHttpResult(
                _ => throw new InvalidOperationException("projector must not run"),
                (Func<Error, int>)(_ => throw new InvalidOperationException("selector must not run"))));
        withSelector.Response.StatusCode.Should().Be(202);

        var observed = default(Error);
        var failure = await HttpResponseProbe.ExecuteAsync(
            Result<string, AppError>.Failure(Missing).ToAcceptedHttpResult(error =>
            {
                observed = error.ToError();
                return observed;
            }));
        using (var body = await HttpResponseProbe.ReadJsonAsync(failure))
        {
            failure.Response.StatusCode.Should().Be(404);
            body.RootElement.GetProperty("code").GetString().Should().Be("missing");
        }

        observed.Should().Be(Missing.ToError());

        var selected = await HttpResponseProbe.ExecuteAsync(
            Result<string, AppError>.Failure(Missing).ToAcceptedHttpResult(
                Project,
                error =>
                {
                    observed = error;
                    return 422;
                }));
        selected.Response.StatusCode.Should().Be(422);

        Action nullError = () =>
            Result<string, AppError>.Success("job").ToAcceptedHttpResult((Func<AppError, Error>)null!);
        Action nullErrorWithSelector = () =>
            Result<string, AppError>.Success("job").ToAcceptedHttpResult((Func<AppError, Error>)null!, _ => 404);
        Action nullSelector = () =>
            Result<string, AppError>.Success("job").ToAcceptedHttpResult(Project, (Func<Error, int>)null!);

        nullError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullErrorWithSelector.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN an <see cref="Error"/>
    /// WHEN <c>ToProblemHttpResult</c> converts it
    /// THEN it MUST render the mapped ProblemDetails and honour a custom status selector.
    /// </summary>
    [Fact]
    public async Task ToProblemHttpResult_ShouldRenderProblemAndHonourSelector()
    {
        var error = Missing.ToError();

        var context = await HttpResponseProbe.ExecuteAsync(error.ToProblemHttpResult());
        using (var body = await HttpResponseProbe.ReadJsonAsync(context))
        {
            var root = body.RootElement;
            context.Response.StatusCode.Should().Be(404);
            root.GetProperty("status").GetInt32().Should().Be(404);
            root.GetProperty("title").GetString().Should().Be("Not Found");
            root.GetProperty("detail").GetString().Should().Be("not there");
            root.GetProperty("code").GetString().Should().Be("missing");
        }

        var selected = await HttpResponseProbe.ExecuteAsync(error.ToProblemHttpResult(_ => 422));
        selected.Response.StatusCode.Should().Be(422);

        Action nullSelector = () => error.ToProblemHttpResult(null!);
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN a unit result
    /// WHEN <c>ToNoContentActionResult</c> converts it
    /// THEN success MUST be a <see cref="NoContentResult"/> and failure the mapped ObjectResult.
    /// </summary>
    [Fact]
    public void ToNoContentActionResult_ShouldReturnNoContentAndMapFailure()
    {
        var success = Result.Success().ToNoContentActionResult();
        success.Should().BeOfType<NoContentResult>().Which.StatusCode.Should().Be(204);

        var failure = Result.Failure(Missing.ToError()).ToNoContentActionResult();
        var objectResult = failure.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(404);
        objectResult.Value.Should().BeOfType<ProblemDetails>()
            .Which.Extensions["code"].Should().Be("missing");

        var observed = default(Error);
        var selected = Result.Failure(Missing.ToError()).ToNoContentActionResult(error =>
        {
            observed = error;
            return 418;
        });
        selected.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(418);
        observed.Should().Be(Missing.ToError());

        Action nullSelector = () => Result.Success().ToNoContentActionResult(null!);
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN a generic result
    /// WHEN <c>ToCreatedActionResult</c> converts it
    /// THEN success MUST be a <see cref="CreatedResult"/> carrying Location and value, and failure
    /// MUST map through the default or custom selector.
    /// </summary>
    [Fact]
    public void ToCreatedActionResult_Generic_ShouldReturnCreatedResultAndMapFailure()
    {
        var success = Result<int>.Success(7).ToCreatedActionResult("/items/7");
        var created = success.Result.Should().BeOfType<CreatedResult>().Subject;
        created.Location.Should().Be("/items/7");
        created.Value.Should().Be(7);
        created.StatusCode.Should().Be(201);

        var withSelector = Result<int>.Success(7).ToCreatedActionResult(
            "/items/7",
            _ => throw new InvalidOperationException("selector must not run"));
        withSelector.Result.Should().BeOfType<CreatedResult>();

        var failure = Result<int>.Failure(Missing.ToError()).ToCreatedActionResult("/items/7");
        var objectResult = failure.Result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(404);
        objectResult.Value.Should().BeOfType<ProblemDetails>()
            .Which.Extensions["code"].Should().Be("missing");

        var selected = Result<int>.Failure(Missing.ToError()).ToCreatedActionResult("/items/7", _ => 422);
        selected.Result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(422);

        Action nullLocation = () => Result<int>.Success(7).ToCreatedActionResult((string)null!);
        Action nullLocationWithSelector = () => Result<int>.Success(7).ToCreatedActionResult((string)null!, _ => 404);
        Action nullSelector = () => Result<int>.Success(7).ToCreatedActionResult("/items/7", (Func<Error, int>)null!);
        nullLocation.Should().Throw<ArgumentNullException>().WithParameterName("location");
        nullLocationWithSelector.Should().Throw<ArgumentNullException>().WithParameterName("location");
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN a typed result
    /// WHEN <c>ToCreatedActionResult</c> converts it
    /// THEN success MUST be a <see cref="CreatedResult"/> without invoking the projector and
    /// failure MUST project the typed error through the default or custom mapping.
    /// </summary>
    [Fact]
    public void ToCreatedActionResult_Typed_ShouldReturnCreatedResultAndProjectFailure()
    {
        var calls = 0;
        var success = Result<int, AppError>.Success(7).ToCreatedActionResult("/items/7", error =>
        {
            calls++;
            return error.ToError();
        });
        var created = success.Result.Should().BeOfType<CreatedResult>().Subject;
        created.Location.Should().Be("/items/7");
        created.Value.Should().Be(7);
        calls.Should().Be(0);

        var withSelector = Result<int, AppError>.Success(7).ToCreatedActionResult(
            "/items/7",
            _ => throw new InvalidOperationException("projector must not run"),
            (Func<Error, int>)(_ => throw new InvalidOperationException("selector must not run")));
        withSelector.Result.Should().BeOfType<CreatedResult>();

        var observed = default(Error);
        var failure = Result<int, AppError>.Failure(Missing).ToCreatedActionResult("/items/7", error =>
        {
            observed = error.ToError();
            return observed;
        });
        failure.Result.Should().BeOfType<ObjectResult>()
            .Which.StatusCode.Should().Be(404);
        failure.Result.Should().BeOfType<ObjectResult>()
            .Which.Value.Should().BeOfType<ProblemDetails>()
            .Which.Extensions["code"].Should().Be("missing");
        observed.Should().Be(Missing.ToError());

        var selected = Result<int, AppError>.Failure(Missing).ToCreatedActionResult(
            "/items/7",
            Project,
            error =>
            {
                observed = error;
                return 422;
            });
        selected.Result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(422);
        observed.Should().Be(Missing.ToError());

        Action nullLocation = () => Result<int, AppError>.Success(7).ToCreatedActionResult((string)null!, Project);
        Action nullLocationWithSelector = () =>
            Result<int, AppError>.Success(7).ToCreatedActionResult((string)null!, Project, _ => 404);
        Action nullError = () =>
            Result<int, AppError>.Success(7).ToCreatedActionResult("/items/7", (Func<AppError, Error>)null!);
        Action nullErrorWithSelector = () =>
            Result<int, AppError>.Success(7).ToCreatedActionResult("/items/7", (Func<AppError, Error>)null!, _ => 404);
        Action nullSelector = () =>
            Result<int, AppError>.Success(7).ToCreatedActionResult("/items/7", Project, (Func<Error, int>)null!);

        nullLocation.Should().Throw<ArgumentNullException>().WithParameterName("location");
        nullLocationWithSelector.Should().Throw<ArgumentNullException>().WithParameterName("location");
        nullError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullErrorWithSelector.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN a generic result
    /// WHEN <c>ToAcceptedActionResult</c> converts it
    /// THEN success MUST be an <see cref="AcceptedResult"/> carrying the value without a Location
    /// and failure MUST map through the default or custom selector.
    /// </summary>
    [Fact]
    public void ToAcceptedActionResult_Generic_ShouldReturnAcceptedResultAndMapFailure()
    {
        var success = Result<string>.Success("job").ToAcceptedActionResult();
        var accepted = success.Result.Should().BeOfType<AcceptedResult>().Subject;
        accepted.Value.Should().Be("job");
        accepted.Location.Should().BeNull();
        accepted.StatusCode.Should().Be(202);

        var withSelector = Result<string>.Success("job").ToAcceptedActionResult(
            _ => throw new InvalidOperationException("selector must not run"));
        withSelector.Result.Should().BeOfType<AcceptedResult>();

        var failure = Result<string>.Failure(Missing.ToError()).ToAcceptedActionResult();
        var objectResult = failure.Result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(404);
        objectResult.Value.Should().BeOfType<ProblemDetails>()
            .Which.Extensions["code"].Should().Be("missing");

        var selected = Result<string>.Failure(Missing.ToError()).ToAcceptedActionResult(_ => 422);
        selected.Result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(422);

        Action nullSelector = () => Result<string>.Success("job").ToAcceptedActionResult((Func<Error, int>)null!);
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN a typed result
    /// WHEN <c>ToAcceptedActionResult</c> converts it
    /// THEN success MUST be an <see cref="AcceptedResult"/> without invoking the projector and
    /// failure MUST project the typed error through the default or custom mapping.
    /// </summary>
    [Fact]
    public void ToAcceptedActionResult_Typed_ShouldReturnAcceptedResultAndProjectFailure()
    {
        var calls = 0;
        var success = Result<string, AppError>.Success("job").ToAcceptedActionResult(error =>
        {
            calls++;
            return error.ToError();
        });
        var accepted = success.Result.Should().BeOfType<AcceptedResult>().Subject;
        accepted.Value.Should().Be("job");
        accepted.Location.Should().BeNull();
        calls.Should().Be(0);

        var withSelector = Result<string, AppError>.Success("job").ToAcceptedActionResult(
            _ => throw new InvalidOperationException("projector must not run"),
            (Func<Error, int>)(_ => throw new InvalidOperationException("selector must not run")));
        withSelector.Result.Should().BeOfType<AcceptedResult>();

        var observed = default(Error);
        var failure = Result<string, AppError>.Failure(Missing).ToAcceptedActionResult(error =>
        {
            observed = error.ToError();
            return observed;
        });
        failure.Result.Should().BeOfType<ObjectResult>()
            .Which.StatusCode.Should().Be(404);
        failure.Result.Should().BeOfType<ObjectResult>()
            .Which.Value.Should().BeOfType<ProblemDetails>()
            .Which.Extensions["code"].Should().Be("missing");
        observed.Should().Be(Missing.ToError());

        var selected = Result<string, AppError>.Failure(Missing).ToAcceptedActionResult(
            Project,
            error =>
            {
                observed = error;
                return 422;
            });
        selected.Result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(422);
        observed.Should().Be(Missing.ToError());

        Action nullError = () =>
            Result<string, AppError>.Success("job").ToAcceptedActionResult((Func<AppError, Error>)null!);
        Action nullErrorWithSelector = () =>
            Result<string, AppError>.Success("job").ToAcceptedActionResult((Func<AppError, Error>)null!, _ => 404);
        Action nullSelector = () =>
            Result<string, AppError>.Success("job").ToAcceptedActionResult(Project, (Func<Error, int>)null!);

        nullError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullErrorWithSelector.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN an <see cref="Error"/>
    /// WHEN <c>ToProblemActionResult</c> converts it
    /// THEN it MUST render the mapped ObjectResult and honour a custom status selector.
    /// </summary>
    [Fact]
    public void ToProblemActionResult_ShouldRenderProblemAndHonourSelector()
    {
        var error = Missing.ToError();

        var actionResult = error.ToProblemActionResult();
        var objectResult = actionResult.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(404);
        var problem = objectResult.Value.Should().BeOfType<ProblemDetails>().Subject;
        problem.Status.Should().Be(404);
        problem.Detail.Should().Be("not there");
        problem.Extensions["code"].Should().Be("missing");

        var selected = error.ToProblemActionResult(_ => 422);
        selected.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(422);

        Action nullSelector = () => error.ToProblemActionResult(null!);
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }
}
