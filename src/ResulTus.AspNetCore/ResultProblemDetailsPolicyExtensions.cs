// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ResulTus.AspNetCore;

/// <summary>
/// Opts into a response-detail policy for ProblemDetails produced by the result adapters.
/// </summary>
/// <remarks>
/// Existing conversions keep their original behavior. Applying the policy removes the detail
/// of HTTP 500–599 problems by default, preserves the status and code, and attaches the request
/// trace identifier, using the current activity ID when available. Client errors and non-problem
/// responses are unchanged. Only opt into
/// server-error details in a trusted diagnostic environment. Codes and custom extensions must
/// not contain secrets; the policy does not sanitize arbitrary response fields.
/// </remarks>
public static class ResultProblemDetailsPolicyExtensions
{
    /// <summary>
    /// Applies the response-detail policy to a Minimal API result before it is executed.
    /// </summary>
    /// <param name="result">The converted response.</param>
    /// <param name="context">The current request, used for correlation.</param>
    /// <param name="includeServerErrorDetails">Whether to retain the detail of a 5xx problem.</param>
    /// <returns>The same response with its problem document updated in place, if applicable.</returns>
    public static IResult WithProblemDetailsPolicy(
        this IResult result, HttpContext context, bool includeServerErrorDetails = false)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(context);

        if (result is ProblemHttpResult problemResult)
        {
            Apply(problemResult.ProblemDetails, problemResult.StatusCode, context, includeServerErrorDetails);
        }

        return result;
    }

    /// <summary>
    /// Applies the response-detail policy to an MVC action result before it is executed.
    /// </summary>
    /// <param name="result">The converted response.</param>
    /// <param name="context">The current request, used for correlation.</param>
    /// <param name="includeServerErrorDetails">Whether to retain the detail of a 5xx problem.</param>
    /// <returns>The same response with its problem document updated in place, if applicable.</returns>
    public static IActionResult WithProblemDetailsPolicy(
        this IActionResult result, HttpContext context, bool includeServerErrorDetails = false)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(context);

        if (result is ObjectResult { Value: ProblemDetails problem } objectResult)
        {
            Apply(problem, objectResult.StatusCode ?? problem.Status, context, includeServerErrorDetails);
        }

        return result;
    }

    /// <summary>
    /// Applies the response-detail policy to a typed MVC action result.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The converted response.</param>
    /// <param name="context">The current request, used for correlation.</param>
    /// <param name="includeServerErrorDetails">Whether to retain the detail of a 5xx problem.</param>
    /// <returns>The same typed response, leaving a successful value unchanged.</returns>
    public static ActionResult<T> WithProblemDetailsPolicy<T>(
        this ActionResult<T> result, HttpContext context, bool includeServerErrorDetails = false)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(context);

        result.Result?.WithProblemDetailsPolicy(context, includeServerErrorDetails);
        return result;
    }

    /// <summary>
    /// Applies the response-detail policy to problems produced by a Minimal API route.
    /// </summary>
    /// <param name="builder">The builder for the route.</param>
    /// <param name="includeServerErrorDetails">Whether to retain the detail of a 5xx problem.</param>
    /// <returns>The same route builder.</returns>
    /// <remarks>
    /// Register this filter before <c>WithResultMapping()</c> so it sees the converted
    /// <see cref="IResult"/> on the way back out of the endpoint filter pipeline.
    /// </remarks>
    public static RouteHandlerBuilder WithProblemDetailsPolicy(
        this RouteHandlerBuilder builder, bool includeServerErrorDetails = false)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.AddEndpointFilter(async (context, next) =>
        {
            var value = await next(context).ConfigureAwait(false);
            return value is IResult result
                ? result.WithProblemDetailsPolicy(context.HttpContext, includeServerErrorDetails)
                : value;
        });
    }

    private static void Apply(
        ProblemDetails problem, int? statusCode, HttpContext context, bool includeServerErrorDetails)
    {
        if (statusCode is < 500 or > 599 or null)
        {
            return;
        }

        if (!includeServerErrorDetails)
        {
            problem.Detail = null;
        }

        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
    }
}
