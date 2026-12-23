// Copyright (c) ResulTus. All rights reserved.

using Microsoft.AspNetCore.Mvc;
using ResulTus.Validation;

namespace ResulTus.AspNetCore.Tests;

/// <summary>
/// Tests for the Arquitectura adoption helpers: validation-selector overloads on 204/201/202,
/// value-driven Location factories and the ValidationErrors problem conversions.
/// </summary>
public class AdoptionExtensionsTests
{
    private static readonly AppError Missing = new("missing", "not there");

    private static readonly ValidationErrors NameErrors = new(
    [
        new ValidationIssue("Name", "required"),
        new ValidationIssue("Name", "too short"),
        new ValidationIssue("", "object-level problem"),
    ]);

    private static readonly AppError Invalid = new("invalid", null, NameErrors);

    private static Error Project(AppError error) => error.ToError();

    /// <summary>
    /// GIVEN typed results with and without validation errors
    /// WHEN <c>ToNoContentHttpResult</c> converts them
    /// THEN success MUST be 204, a selected validation failure MUST be a 400 with the errors map
    /// without invoking the error projector, and a null selection MUST fall back to the projected
    /// error and status selector.
    /// </summary>
    [Fact]
    public async Task TypedNoContent_WithValidationSelector_ShouldReturn204OrValidationProblem()
    {
        var success = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Success(7).ToNoContentHttpResult(
                (Func<AppError, Error>)(_ => throw new InvalidOperationException("error selector must not run")),
                (Func<AppError, ValidationErrors?>)(_ => throw new InvalidOperationException("validation selector must not run"))));
        success.Response.StatusCode.Should().Be(204);
        success.Response.Body.Length.Should().Be(0);

        var errorCalls = 0;
        var validationContext = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Failure(Invalid).ToNoContentHttpResult(
                error =>
                {
                    errorCalls++;
                    return error.ToError();
                },
                error => error.Errors));
        validationContext.Response.StatusCode.Should().Be(400);
        errorCalls.Should().Be(0);

        using (var body = await HttpResponseProbe.ReadJsonAsync(validationContext))
        {
            var root = body.RootElement;
            root.GetProperty("status").GetInt32().Should().Be(400);
            root.GetProperty("title").GetString().Should().Be("Bad Request");
            var errors = root.GetProperty("errors");
            errors.GetProperty("Name").GetArrayLength().Should().Be(2);
            errors.GetProperty("").GetArrayLength().Should().Be(1);
        }

        var fallback = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Failure(Missing).ToNoContentHttpResult(
                Project,
                error => error.Errors,
                _ => 418));
        fallback.Response.StatusCode.Should().Be(418);
        using (var body = await HttpResponseProbe.ReadJsonAsync(fallback))
        {
            body.RootElement.GetProperty("code").GetString().Should().Be("missing");
        }

        Action nullError = () => Result<int, AppError>.Success(7).ToNoContentHttpResult((Func<AppError, Error>)null!);
        Action nullValidation = () => Result<int, AppError>.Success(7).ToNoContentHttpResult(Project, (Func<AppError, ValidationErrors?>)null!);
        Action nullStatus = () => Result<int, AppError>.Success(7).ToNoContentHttpResult(Project, error => error.Errors, (Func<Error, int>)null!);
        nullError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullValidation.Should().Throw<ArgumentNullException>().WithParameterName("validationSelector");
        nullStatus.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN typed and generic results
    /// WHEN <c>ToNoContentHttpResult</c> uses the error-selector-only overloads
    /// THEN success MUST be 204 and failure MUST project the typed error.
    /// </summary>
    [Fact]
    public async Task TypedNoContent_WithErrorSelectorOnly_ShouldMapFailure()
    {
        var success = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Success(7).ToNoContentHttpResult(error =>
            {
                throw new InvalidOperationException("error selector must not run");
            }));
        success.Response.StatusCode.Should().Be(204);

        var failure = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Failure(Missing).ToNoContentHttpResult(Project, _ => 422));
        failure.Response.StatusCode.Should().Be(422);
        using var body = await HttpResponseProbe.ReadJsonAsync(failure);
        body.RootElement.GetProperty("code").GetString().Should().Be("missing");
    }

    /// <summary>
    /// GIVEN a success value
    /// WHEN <c>ToCreatedHttpResult</c> uses a Location factory
    /// THEN the Location MUST be computed from the value, the factory MUST not run on failure and
    /// a null location MUST be rejected.
    /// </summary>
    [Fact]
    public async Task Created_WithLocationFactory_ShouldComputeLocationFromTheValue()
    {
        var generic = await HttpResponseProbe.ExecuteAsync(
            Result<int>.Success(7).ToCreatedHttpResult(value => $"/items/{value}"));
        using (var body = await HttpResponseProbe.ReadJsonAsync(generic))
        {
            generic.Response.StatusCode.Should().Be(201);
            generic.Response.Headers.Location.ToString().Should().Be("/items/7");
            body.RootElement.GetInt32().Should().Be(7);
        }

        var factoryCalls = 0;
        var failure = await HttpResponseProbe.ExecuteAsync(
            Result<int>.Failure(Missing.ToError()).ToCreatedHttpResult(
                value =>
                {
                    factoryCalls++;
                    return $"/items/{value}";
                },
                _ => 422));
        failure.Response.StatusCode.Should().Be(422);
        factoryCalls.Should().Be(0);

        Action nullLocation = () => Result<int>.Success(7).ToCreatedHttpResult(value => (string)null!);
        nullLocation.Should().Throw<InvalidOperationException>();

        var observed = default(Error);
        var selected = await HttpResponseProbe.ExecuteAsync(
            Result<int>.Failure(Missing.ToError()).ToCreatedHttpResult(
                value => $"/items/{value}",
                error =>
                {
                    observed = error;
                    return 418;
                }));
        selected.Response.StatusCode.Should().Be(418);
        observed.Should().Be(Missing.ToError());

        Action nullFactory = () => Result<int>.Success(7).ToCreatedHttpResult((Func<int, string>)null!);
        Action nullFactoryWithSelector = () => Result<int>.Success(7).ToCreatedHttpResult((Func<int, string>)null!, _ => 404);
        Action nullSelector = () => Result<int>.Success(7).ToCreatedHttpResult(value => $"/items/{value}", (Func<Error, int>)null!);

        nullFactory.Should().Throw<ArgumentNullException>().WithParameterName("locationFactory");
        nullFactoryWithSelector.Should().Throw<ArgumentNullException>().WithParameterName("locationFactory");
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN a typed failure carrying validation errors
    /// WHEN <c>ToCreatedHttpResult</c> converts it with a validation selector
    /// THEN the 400 errors map MUST win over the projected error and the location factory MUST not
    /// run; a null selection MUST fall back to the projected error.
    /// </summary>
    [Fact]
    public async Task TypedCreated_WithValidationSelector_ShouldRenderErrorsMap()
    {
        var factoryCalls = 0;
        var errorCalls = 0;
        var success = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Success(7).ToCreatedHttpResult(
                value =>
                {
                    factoryCalls++;
                    return $"/items/{value}";
                },
                error =>
                {
                    errorCalls++;
                    return error.ToError();
                },
                error => error.Errors));
        success.Response.StatusCode.Should().Be(201);
        success.Response.Headers.Location.ToString().Should().Be("/items/7");
        factoryCalls.Should().Be(1);
        errorCalls.Should().Be(0);

        var validationContext = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Failure(Invalid).ToCreatedHttpResult(
                value =>
                {
                    factoryCalls++;
                    return $"/items/{value}";
                },
                error =>
                {
                    errorCalls++;
                    return error.ToError();
                },
                error => error.Errors));
        validationContext.Response.StatusCode.Should().Be(400);
        factoryCalls.Should().Be(1);
        errorCalls.Should().Be(0);
        using (var body = await HttpResponseProbe.ReadJsonAsync(validationContext))
        {
            body.RootElement.GetProperty("errors").GetProperty("Name").GetArrayLength().Should().Be(2);
        }

        var stringLocation = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Failure(Invalid).ToCreatedHttpResult("/items/7", Project, error => error.Errors));
        stringLocation.Response.StatusCode.Should().Be(400);
        using (var body = await HttpResponseProbe.ReadJsonAsync(stringLocation))
        {
            body.RootElement.GetProperty("errors").GetProperty("").GetArrayLength().Should().Be(1);
        }

        var fallback = await HttpResponseProbe.ExecuteAsync(
            Result<int, AppError>.Failure(Missing).ToCreatedHttpResult(
                value => $"/items/{value}",
                Project,
                error => error.Errors,
                _ => 422));
        fallback.Response.StatusCode.Should().Be(422);
        using (var body = await HttpResponseProbe.ReadJsonAsync(fallback))
        {
            body.RootElement.GetProperty("code").GetString().Should().Be("missing");
        }

        Action nullFactory = () => Result<int, AppError>.Success(7)
            .ToCreatedHttpResult((Func<int, string>)null!, Project);
        Action nullError = () => Result<int, AppError>.Success(7)
            .ToCreatedHttpResult(value => $"/items/{value}", (Func<AppError, Error>)null!);
        Action nullValidation = () => Result<int, AppError>.Success(7)
            .ToCreatedHttpResult(value => $"/items/{value}", Project, (Func<AppError, ValidationErrors?>)null!);
        Action nullStatus = () => Result<int, AppError>.Success(7)
            .ToCreatedHttpResult(value => $"/items/{value}", Project, error => error.Errors, (Func<Error, int>)null!);
        Action nullReturningFactory = () => Result<int, AppError>.Success(7)
            .ToCreatedHttpResult(value => (string)null!, Project, error => error.Errors);

        nullFactory.Should().Throw<ArgumentNullException>().WithParameterName("locationFactory");
        nullError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullValidation.Should().Throw<ArgumentNullException>().WithParameterName("validationSelector");
        nullStatus.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
        nullReturningFactory.Should().Throw<InvalidOperationException>();
    }

    /// <summary>
    /// GIVEN a typed result
    /// WHEN <c>ToAcceptedHttpResult</c> converts it with a validation selector
    /// THEN success MUST be 202, a validation failure MUST be a 400 with the errors map and a null
    /// selection MUST fall back to the projected error.
    /// </summary>
    [Fact]
    public async Task TypedAccepted_WithValidationSelector_ShouldReturn202OrValidationProblem()
    {
        var success = await HttpResponseProbe.ExecuteAsync(
            Result<string, AppError>.Success("job").ToAcceptedHttpResult(
                (Func<AppError, Error>)(_ => throw new InvalidOperationException("error selector must not run")),
                (Func<AppError, ValidationErrors?>)(_ => throw new InvalidOperationException("validation selector must not run"))));
        success.Response.StatusCode.Should().Be(202);
        using (var body = await HttpResponseProbe.ReadJsonAsync(success))
        {
            body.RootElement.GetString().Should().Be("job");
        }

        var validationContext = await HttpResponseProbe.ExecuteAsync(
            Result<string, AppError>.Failure(Invalid).ToAcceptedHttpResult(Project, error => error.Errors));
        validationContext.Response.StatusCode.Should().Be(400);
        using (var body = await HttpResponseProbe.ReadJsonAsync(validationContext))
        {
            body.RootElement.GetProperty("errors").GetProperty("Name").GetArrayLength().Should().Be(2);
        }

        var fallback = await HttpResponseProbe.ExecuteAsync(
            Result<string, AppError>.Failure(Missing).ToAcceptedHttpResult(Project, error => error.Errors, _ => 422));
        fallback.Response.StatusCode.Should().Be(422);

        Action nullError = () => Result<string, AppError>.Success("job")
            .ToAcceptedHttpResult((Func<AppError, Error>)null!, error => error.Errors);
        Action nullValidation = () => Result<string, AppError>.Success("job")
            .ToAcceptedHttpResult(Project, (Func<AppError, ValidationErrors?>)null!);
        Action nullStatus = () => Result<string, AppError>.Success("job")
            .ToAcceptedHttpResult(Project, error => error.Errors, (Func<Error, int>)null!);
        nullError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullValidation.Should().Throw<ArgumentNullException>().WithParameterName("validationSelector");
        nullStatus.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN validation errors
    /// WHEN <c>ToProblemHttpResult</c> renders them
    /// THEN the response MUST be a 400 ProblemDetails carrying every field message, and null MUST
    /// throw.
    /// </summary>
    [Fact]
    public async Task ValidationErrors_ToProblemHttpResult_ShouldRenderErrorsMap()
    {
        var context = await HttpResponseProbe.ExecuteAsync(NameErrors.ToProblemHttpResult());
        context.Response.StatusCode.Should().Be(400);

        using var body = await HttpResponseProbe.ReadJsonAsync(context);
        var root = body.RootElement;
        root.GetProperty("status").GetInt32().Should().Be(400);
        root.GetProperty("title").GetString().Should().Be("Bad Request");
        root.GetProperty("errors").GetProperty("Name").EnumerateArray()
            .Select(message => message.GetString())
            .Should().Equal("required", "too short");
        root.GetProperty("errors").GetProperty("").GetArrayLength().Should().Be(1);

        Action nullErrors = () => ((ValidationErrors)null!).ToProblemHttpResult();
        nullErrors.Should().Throw<ArgumentNullException>().WithParameterName("validationErrors");
    }

    /// <summary>
    /// GIVEN typed results with and without validation errors
    /// WHEN the MVC helpers convert them with validation selectors
    /// THEN success MUST render the named action result, a validation failure MUST be a 400
    /// ObjectResult with the errors map, and null selections MUST fall back to the mapped error.
    /// </summary>
    [Fact]
    public void MvcValidationSelectors_ShouldRenderNamedResultsAndErrorsMap()
    {
        var noContent = Result<int, AppError>.Success(7).ToNoContentActionResult(Project, error => error.Errors);
        noContent.Result.Should().BeOfType<NoContentResult>().Which.StatusCode.Should().Be(204);

        var noContentFailure = Result<int, AppError>.Failure(Invalid).ToNoContentActionResult(Project, error => error.Errors);
        var noContentProblem = noContentFailure.Result.Should().BeOfType<ObjectResult>().Subject;
        noContentProblem.StatusCode.Should().Be(400);
        noContentProblem.Value.Should().BeOfType<ProblemDetails>().Which.Extensions.Should().ContainKey("errors");

        var noContentFallback = Result<int, AppError>.Failure(Missing)
            .ToNoContentActionResult(Project, error => error.Errors, _ => 418);
        noContentFallback.Result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(418);

        var created = Result<int, AppError>.Success(7).ToCreatedActionResult(
            value => $"/items/{value}",
            Project,
            error => error.Errors);
        var createdResult = created.Result.Should().BeOfType<CreatedResult>().Subject;
        createdResult.Location.Should().Be("/items/7");
        createdResult.Value.Should().Be(7);

        var createdFailure = Result<int, AppError>.Failure(Invalid).ToCreatedActionResult(
            "/items/7",
            Project,
            error => error.Errors);
        createdFailure.Result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(400);

        var acceptedFailure = Result<string, AppError>.Failure(Invalid).ToAcceptedActionResult(
            Project,
            error => error.Errors);
        acceptedFailure.Result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(400);

        var acceptedSuccess = Result<string, AppError>.Success("job").ToAcceptedActionResult(
            Project,
            error => error.Errors);
        acceptedSuccess.Result.Should().BeOfType<AcceptedResult>().Which.Value.Should().Be("job");
    }

    /// <summary>
    /// GIVEN generic results and MVC created/accepted helpers
    /// WHEN the Location factory and validation overloads are used
    /// THEN they MUST follow the same success, mapping and null-argument contracts.
    /// </summary>
    [Fact]
    public void MvcCreatedAndProblemHelpers_ShouldHonourFactoriesAndGuards()
    {
        var created = Result<int>.Success(7).ToCreatedActionResult(value => $"/items/{value}");
        var createdResult = created.Result.Should().BeOfType<CreatedResult>().Subject;
        createdResult.Location.Should().Be("/items/7");
        createdResult.Value.Should().Be(7);

        var typedCreated = Result<int, AppError>.Success(7).ToCreatedActionResult(
            value => $"/items/{value}",
            Project);
        typedCreated.Result.Should().BeOfType<CreatedResult>().Which.Location.Should().Be("/items/7");

        var typedFailed = Result<int, AppError>.Failure(Missing).ToCreatedActionResult(
            value => $"/items/{value}",
            Project,
            error => error.Errors,
            _ => 422);
        typedFailed.Result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(422);

        var problem = NameErrors.ToProblemActionResult();
        var problemResult = problem.Should().BeOfType<ObjectResult>().Subject;
        problemResult.StatusCode.Should().Be(400);
        problemResult.Value.Should().BeOfType<ProblemDetails>().Which.Extensions.Should().ContainKey("errors");

        Action nullFactory = () => Result<int>.Success(7).ToCreatedActionResult((Func<int, string>)null!);
        Action nullFactoryWithSelector = () => Result<int>.Success(7).ToCreatedActionResult((Func<int, string>)null!, _ => 404);
        Action nullSelector = () => Result<int>.Success(7).ToCreatedActionResult(value => $"/items/{value}", (Func<Error, int>)null!);
        Action nullTypedFactory = () => Result<int, AppError>.Success(7).ToCreatedActionResult((Func<int, string>)null!, Project);
        Action nullTypedError = () => Result<int, AppError>.Success(7).ToCreatedActionResult(value => $"/items/{value}", (Func<AppError, Error>)null!);
        Action nullTypedValidation = () => Result<int, AppError>.Success(7).ToCreatedActionResult(
            value => $"/items/{value}",
            Project,
            (Func<AppError, ValidationErrors?>)null!);
        Action nullTypedStatus = () => Result<int, AppError>.Success(7).ToCreatedActionResult(
            value => $"/items/{value}",
            Project,
            error => error.Errors,
            (Func<Error, int>)null!);
        Action nullReturningFactory = () => Result<int>.Success(7).ToCreatedActionResult(value => (string)null!);
        Action nullTypedReturningFactory = () => Result<int, AppError>.Success(7).ToCreatedActionResult(
            value => (string)null!,
            Project,
            error => error.Errors);
        Action nullErrors = () => ((ValidationErrors)null!).ToProblemActionResult();
        Action nullNoContentError = () => Result<int, AppError>.Success(7).ToNoContentActionResult((Func<AppError, Error>)null!);
        Action nullNoContentValidation = () => Result<int, AppError>.Success(7).ToNoContentActionResult(Project, (Func<AppError, ValidationErrors?>)null!);
        Action nullNoContentStatus = () => Result<int, AppError>.Success(7).ToNoContentActionResult(Project, error => error.Errors, (Func<Error, int>)null!);
        Action nullAcceptedError = () => Result<string, AppError>.Success("job").ToAcceptedActionResult((Func<AppError, Error>)null!);
        Action nullAcceptedValidation = () => Result<string, AppError>.Success("job").ToAcceptedActionResult(Project, (Func<AppError, ValidationErrors?>)null!);
        Action nullAcceptedStatus = () => Result<string, AppError>.Success("job").ToAcceptedActionResult(Project, error => error.Errors, (Func<Error, int>)null!);

        nullFactory.Should().Throw<ArgumentNullException>().WithParameterName("locationFactory");
        nullFactoryWithSelector.Should().Throw<ArgumentNullException>().WithParameterName("locationFactory");
        nullSelector.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
        nullTypedFactory.Should().Throw<ArgumentNullException>().WithParameterName("locationFactory");
        nullTypedError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullTypedValidation.Should().Throw<ArgumentNullException>().WithParameterName("validationSelector");
        nullTypedStatus.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
        nullReturningFactory.Should().Throw<InvalidOperationException>();
        nullTypedReturningFactory.Should().Throw<InvalidOperationException>();
        nullErrors.Should().Throw<ArgumentNullException>().WithParameterName("validationErrors");
        nullNoContentError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullNoContentValidation.Should().Throw<ArgumentNullException>().WithParameterName("validationSelector");
        nullNoContentStatus.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
        nullAcceptedError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullAcceptedValidation.Should().Throw<ArgumentNullException>().WithParameterName("validationSelector");
        nullAcceptedStatus.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }
}
