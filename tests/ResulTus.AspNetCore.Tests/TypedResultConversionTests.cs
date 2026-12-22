// Copyright (c) ResulTus. All rights reserved.

using Microsoft.AspNetCore.Mvc;
using ResulTus.Validation;

namespace ResulTus.AspNetCore.Tests;

/// <summary>
/// Tests for the typed conversions carrying <c>Result&lt;TSuccess, TError&gt;</c>, including the
/// error projector, custom status selector and validation selector.
/// </summary>
public class TypedResultConversionTests
{
    private static readonly AppError Missing = new("missing", "not there");
    private static readonly AppError WithValidation = new(
        "validation",
        null,
        new ValidationErrors(
        [
            new ValidationIssue("Name", "required"),
            new ValidationIssue("Name", "too short"),
        ]));

    private static Error Project(AppError error) => error.ToError();

    /// <summary>
    /// GIVEN a successful typed result
    /// WHEN every HTTP overload converts it
    /// THEN each MUST return <c>200 OK</c> with the value and MUST NOT invoke any selector.
    /// </summary>
    [Fact]
    public async Task TypedSuccess_ToHttpResult_ShouldBeOkAndSkipSelectors()
    {
        var result = Result<int, AppError>.Success(42);
        var errorCalls = 0;
        var validationCalls = 0;
        var statusCalls = 0;

        var one = result.ToHttpResult(error =>
        {
            errorCalls++;
            return error.ToError();
        });
        var two = result.ToHttpResult(Project, _ =>
        {
            statusCalls++;
            return 500;
        });
        var three = result.ToHttpResult(
            error =>
            {
                errorCalls++;
                return error.ToError();
            },
            error =>
            {
                validationCalls++;
                return error.Errors;
            });
        var four = result.ToHttpResult(
            error =>
            {
                errorCalls++;
                return error.ToError();
            },
            error =>
            {
                validationCalls++;
                return error.Errors;
            },
            _ =>
            {
                statusCalls++;
                return 500;
            });

        foreach (var httpResult in new[] { one, two, three, four })
        {
            var context = await HttpResponseProbe.ExecuteAsync(httpResult);
            using var body = await HttpResponseProbe.ReadJsonAsync(context);

            context.Response.StatusCode.Should().Be(200);
            body.RootElement.GetInt32().Should().Be(42);
        }

        errorCalls.Should().Be(0);
        validationCalls.Should().Be(0);
        statusCalls.Should().Be(0);
    }

    /// <summary>
    /// GIVEN a failed typed result
    /// WHEN the HTTP overloads convert it
    /// THEN the default and custom mappings MUST produce the Projected error's ProblemDetails and
    /// the projector MUST run once per conversion.
    /// </summary>
    [Fact]
    public async Task TypedFailure_ToHttpResult_ShouldUseProjectedError()
    {
        var result = Result<int, AppError>.Failure(Missing);
        var calls = 0;
        var observed = default(Error);
        var statusCalls = 0;

        var context = await HttpResponseProbe.ExecuteAsync(result.ToHttpResult(error =>
        {
            calls++;
            return error.ToError();
        }));
        using (var body = await HttpResponseProbe.ReadJsonAsync(context))
        {
            var root = body.RootElement;
            context.Response.StatusCode.Should().Be(404);
            root.GetProperty("status").GetInt32().Should().Be(404);
            root.GetProperty("title").GetString().Should().Be("Not Found");
            root.GetProperty("detail").GetString().Should().Be("not there");
            root.GetProperty("code").GetString().Should().Be("missing");
        }

        calls.Should().Be(1);

        var selected = await HttpResponseProbe.ExecuteAsync(result.ToHttpResult(
            error =>
            {
                observed = error.ToError();
                return observed;
            },
            error =>
            {
                statusCalls++;
                return error.Code == "missing" ? 422 : 500;
            }));
        using (var body = await HttpResponseProbe.ReadJsonAsync(selected))
        {
            selected.Response.StatusCode.Should().Be(422);
            body.RootElement.GetProperty("status").GetInt32().Should().Be(422);
            body.RootElement.GetProperty("code").GetString().Should().Be("missing");
        }

        observed.Should().Be(Missing.ToError());
        statusCalls.Should().Be(1);
    }

    /// <summary>
    /// GIVEN a failed typed result whose validation selector returns errors
    /// WHEN the validation-aware HTTP overloads convert it
    /// THEN they MUST produce the <c>400</c> validation problem and skip the error and status
    /// selectors.
    /// </summary>
    [Fact]
    public async Task TypedFailure_ToHttpResult_WithValidationErrors_ShouldRenderValidationProblem()
    {
        var result = Result<int, AppError>.Failure(WithValidation);
        var errorCalls = 0;
        var statusCalls = 0;
        var validationCalls = 0;

        var defaultMapping = result.ToHttpResult(
            _ =>
            {
                errorCalls++;
                return Error.NotFound("unused");
            },
            error =>
            {
                validationCalls++;
                return error.Errors;
            });
        var customMapping = result.ToHttpResult(
            _ =>
            {
                errorCalls++;
                return Error.NotFound("unused");
            },
            error =>
            {
                validationCalls++;
                return error.Errors;
            },
            _ =>
            {
                statusCalls++;
                return 500;
            });

        foreach (var httpResult in new[] { defaultMapping, customMapping })
        {
            var context = await HttpResponseProbe.ExecuteAsync(httpResult);
            using var body = await HttpResponseProbe.ReadJsonAsync(context);
            var root = body.RootElement;

            context.Response.StatusCode.Should().Be(400);
            root.GetProperty("status").GetInt32().Should().Be(400);
            root.GetProperty("title").GetString().Should().Be("Bad Request");
            var errors = root.GetProperty("errors");
            errors.GetProperty("Name").GetArrayLength().Should().Be(2);
            errors.GetProperty("Name")[0].GetString().Should().Be("required");
        }

        errorCalls.Should().Be(0);
        statusCalls.Should().Be(0);
        validationCalls.Should().Be(2);
    }

    /// <summary>
    /// GIVEN a failed typed result whose validation selector returns <c>null</c>
    /// WHEN the validation-aware HTTP overload converts it
    /// THEN it MUST fall back to the projected error and the custom status selector.
    /// </summary>
    [Fact]
    public async Task TypedFailure_ToHttpResult_WithNullValidation_ShouldFallbackToProjectedError()
    {
        var result = Result<int, AppError>.Failure(Missing);
        var validationCalls = 0;
        var errorCalls = 0;
        var statusCalls = 0;

        var context = await HttpResponseProbe.ExecuteAsync(result.ToHttpResult(
            error =>
            {
                errorCalls++;
                return error.ToError();
            },
            error =>
            {
                validationCalls++;
                return error.Errors;
            },
            _ =>
            {
                statusCalls++;
                return 418;
            }));

        using var body = await HttpResponseProbe.ReadJsonAsync(context);
        context.Response.StatusCode.Should().Be(418);
        body.RootElement.GetProperty("status").GetInt32().Should().Be(418);
        body.RootElement.GetProperty("code").GetString().Should().Be("missing");
        validationCalls.Should().Be(1);
        errorCalls.Should().Be(1);
        statusCalls.Should().Be(1);
    }

    /// <summary>
    /// GIVEN null selectors
    /// WHEN any typed HTTP overload is called, even on a success
    /// THEN it MUST throw <see cref="ArgumentNullException"/> naming the null selector before
    /// inspecting the result.
    /// </summary>
    [Fact]
    public void TypedConversion_ToHttpResult_WithNullSelector_ShouldThrow()
    {
        var success = Result<int, AppError>.Success(1);

        Action nullError = () => success.ToHttpResult((Func<AppError, Error>)null!);
        Action nullStatus = () => success.ToHttpResult(Project, (Func<Error, int>)null!);
        Action nullValidation = () => success.ToHttpResult(Project, (Func<AppError, ValidationErrors?>)null!);
        Action nullValidationWithStatus = () =>
            success.ToHttpResult(Project, (Func<AppError, ValidationErrors?>)null!, _ => 400);
        Action nullStatusWithValidation = () =>
            success.ToHttpResult(Project, error => error.Errors, (Func<Error, int>)null!);

        nullError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullStatus.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
        nullValidation.Should().Throw<ArgumentNullException>().WithParameterName("validationSelector");
        nullValidationWithStatus.Should().Throw<ArgumentNullException>().WithParameterName("validationSelector");
        nullStatusWithValidation.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }

    /// <summary>
    /// GIVEN a successful typed result
    /// WHEN every MVC overload converts it
    /// THEN each MUST carry the value and MUST NOT invoke any selector.
    /// </summary>
    [Fact]
    public void TypedSuccess_ToActionResult_ShouldCarryValueAndSkipSelectors()
    {
        var result = Result<string, AppError>.Success("ok");
        var calls = 0;

        var one = result.ToActionResult(error =>
        {
            calls++;
            return error.ToError();
        });
        var two = result.ToActionResult(Project, _ =>
        {
            calls++;
            return 500;
        });
        var three = result.ToActionResult(
            error =>
            {
                calls++;
                return error.ToError();
            },
            error =>
            {
                calls++;
                return error.Errors;
            });
        var four = result.ToActionResult(
            error =>
            {
                calls++;
                return error.ToError();
            },
            error =>
            {
                calls++;
                return error.Errors;
            },
            _ =>
            {
                calls++;
                return 500;
            });

        foreach (var actionResult in new[] { one, two, three, four })
        {
            actionResult.Value.Should().Be("ok");
            actionResult.Result.Should().BeNull();
        }

        calls.Should().Be(0);
    }

    /// <summary>
    /// GIVEN a failed typed result
    /// WHEN the MVC overloads convert it
    /// THEN the default and custom mappings MUST produce the projected ProblemDetails.
    /// </summary>
    [Fact]
    public void TypedFailure_ToActionResult_ShouldUseProjectedError()
    {
        var result = Result<string, AppError>.Failure(Missing);
        var observed = default(Error);
        var defaultCalls = 0;
        var statusCalls = 0;

        var defaultMapping = result.ToActionResult(error =>
        {
            defaultCalls++;
            return error.ToError();
        });

        var objectResult = defaultMapping.Result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(404);
        var problem = objectResult.Value.Should().BeOfType<ProblemDetails>().Subject;
        problem.Status.Should().Be(404);
        problem.Detail.Should().Be("not there");
        problem.Extensions["code"].Should().Be("missing");

        var custom = result.ToActionResult(
            error =>
            {
                observed = error.ToError();
                return observed;
            },
            error =>
            {
                statusCalls++;
                return error.Code == "missing" ? 422 : 500;
            });

        var customResult = custom.Result.Should().BeOfType<ObjectResult>().Subject;
        customResult.StatusCode.Should().Be(422);
        customResult.Value.Should().BeOfType<ProblemDetails>()
            .Which.Extensions["code"].Should().Be("missing");
        observed.Should().Be(Missing.ToError());
        defaultCalls.Should().Be(1);
        statusCalls.Should().Be(1);
    }

    /// <summary>
    /// GIVEN a failed typed result whose validation selector returns errors
    /// WHEN the validation-aware MVC overloads convert it
    /// THEN they MUST produce the <c>400</c> validation problem and skip the error and status
    /// selectors.
    /// </summary>
    [Fact]
    public void TypedFailure_ToActionResult_WithValidationErrors_ShouldRenderValidationProblem()
    {
        var result = Result<string, AppError>.Failure(WithValidation);
        var errorCalls = 0;
        var statusCalls = 0;
        var validationCalls = 0;

        var defaultMapping = result.ToActionResult(
            _ =>
            {
                errorCalls++;
                return Error.NotFound("unused");
            },
            error =>
            {
                validationCalls++;
                return error.Errors;
            });
        var customMapping = result.ToActionResult(
            _ =>
            {
                errorCalls++;
                return Error.NotFound("unused");
            },
            error =>
            {
                validationCalls++;
                return error.Errors;
            },
            _ =>
            {
                statusCalls++;
                return 500;
            });

        foreach (var actionResult in new[] { defaultMapping, customMapping })
        {
            var objectResult = actionResult.Result.Should().BeOfType<ObjectResult>().Subject;
            objectResult.StatusCode.Should().Be(400);
            var problem = objectResult.Value.Should().BeOfType<ProblemDetails>().Subject;
            problem.Status.Should().Be(400);
            problem.Title.Should().Be("Bad Request");
            problem.Extensions.Should().ContainKey("errors");
        }

        errorCalls.Should().Be(0);
        statusCalls.Should().Be(0);
        validationCalls.Should().Be(2);
    }

    /// <summary>
    /// GIVEN a failed typed result whose validation selector returns <c>null</c>
    /// WHEN the validation-aware MVC overload converts it
    /// THEN it MUST fall back to the projected error and the custom status selector.
    /// </summary>
    [Fact]
    public void TypedFailure_ToActionResult_WithNullValidation_ShouldFallbackToProjectedError()
    {
        var result = Result<string, AppError>.Failure(Missing);
        var validationCalls = 0;
        var errorCalls = 0;
        var statusCalls = 0;

        var actionResult = result.ToActionResult(
            error =>
            {
                errorCalls++;
                return error.ToError();
            },
            error =>
            {
                validationCalls++;
                return error.Errors;
            },
            _ =>
            {
                statusCalls++;
                return 418;
            });

        var objectResult = actionResult.Result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(418);
        objectResult.Value.Should().BeOfType<ProblemDetails>()
            .Which.Extensions["code"].Should().Be("missing");
        validationCalls.Should().Be(1);
        errorCalls.Should().Be(1);
        statusCalls.Should().Be(1);
    }

    /// <summary>
    /// GIVEN null selectors
    /// WHEN any typed MVC overload is called, even on a success
    /// THEN it MUST throw <see cref="ArgumentNullException"/> naming the null selector.
    /// </summary>
    [Fact]
    public void TypedConversion_ToActionResult_WithNullSelector_ShouldThrow()
    {
        var success = Result<int, AppError>.Success(1);

        Action nullError = () => success.ToActionResult((Func<AppError, Error>)null!);
        Action nullStatus = () => success.ToActionResult(Project, (Func<Error, int>)null!);
        Action nullValidation = () => success.ToActionResult(Project, (Func<AppError, ValidationErrors?>)null!);
        Action nullValidationWithStatus = () =>
            success.ToActionResult(Project, (Func<AppError, ValidationErrors?>)null!, _ => 400);
        Action nullStatusWithValidation = () =>
            success.ToActionResult(Project, error => error.Errors, (Func<Error, int>)null!);

        nullError.Should().Throw<ArgumentNullException>().WithParameterName("errorSelector");
        nullStatus.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
        nullValidation.Should().Throw<ArgumentNullException>().WithParameterName("validationSelector");
        nullValidationWithStatus.Should().Throw<ArgumentNullException>().WithParameterName("validationSelector");
        nullStatusWithValidation.Should().Throw<ArgumentNullException>().WithParameterName("statusSelector");
    }
}

/// <summary>
/// A typed error the conversion tests project to an <see cref="Error"/> and optionally carry
/// <see cref="ValidationErrors"/> in.
/// </summary>
/// <param name="Code">The error code.</param>
/// <param name="Message">The optional message.</param>
/// <param name="Errors">The optional structured validation errors.</param>
internal sealed record AppError(string Code, string? Message, ValidationErrors? Errors = null)
{
    /// <summary>
    /// Projects this typed error to the inline <see cref="Error"/> used by the HTTP mapping.
    /// </summary>
    /// <returns>The projected error.</returns>
    internal Error ToError() => Error.NotFound(Code, Message);
}
