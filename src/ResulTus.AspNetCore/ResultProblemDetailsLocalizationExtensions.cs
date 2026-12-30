// Copyright (c) ResulTus. All rights reserved.

using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using ResulTus.Validation;

namespace ResulTus.AspNetCore;

/// <summary>Opt-in text localization for adapter-generated client ProblemDetails.</summary>
/// <remarks>
/// An explicit localizer takes precedence over endpoint metadata, then a localizer registered
/// with ASP.NET Core DI. Without a localizer the original conversion is used. Status selection
/// is independent: an explicit selector takes precedence over contextual status mapping.
/// Only final 4xx responses are localized; server responses retain the existing opt-in
/// <see cref="ResultProblemDetailsPolicyExtensions"/> detail and trace policy.
/// </remarks>
public static class ResultProblemDetailsLocalizationExtensions
{
    /// <summary>Attaches an explicit localizer to endpoint conventions.</summary>
    /// <typeparam name="TBuilder">The concrete ASP.NET Core convention builder.</typeparam>
    /// <param name="builder">The endpoint or group being configured.</param>
    /// <param name="localizer">The localizer, safe for concurrent calls.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <remarks>The most significant (last) localizer metadata entry wins.</remarks>
    public static TBuilder WithResultProblemDetailsLocalizer<TBuilder>(
        this TBuilder builder, IResultProblemDetailsLocalizer localizer)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(localizer);
        builder.Add(endpoint => endpoint.Metadata.Add(localizer));
        return builder;
    }

    /// <summary>Renders an error as a client-localized Minimal API problem when configured.</summary>
    /// <param name="error">The error to render.</param>
    /// <param name="context">The current request context.</param>
    /// <param name="localizer">An optional per-call localizer overriding endpoint and DI configuration.</param>
    /// <param name="statusSelector">An optional per-call status selector overriding contextual mapping.</param>
    /// <returns>The problem result with its original machine-readable contract.</returns>
    /// <exception cref="ArgumentNullException">The context is null.</exception>
    public static IResult ToLocalizedProblemHttpResult(
        this Error error, HttpContext context, IResultProblemDetailsLocalizer? localizer = null,
        Func<Error, int>? statusSelector = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        var status = (statusSelector ?? context.GetResultStatusSelector())(error);
        var selected = ResolveClientLocalizer(context, status, localizer);
        return selected is null
            ? error.ToProblemHttpResult(_ => status)
            : Results.Problem(LocalizeProblem(error, status, selected, GetCulture(context)));
    }

    /// <summary>Renders an error as a client-localized MVC problem when configured.</summary>
    /// <param name="error">The error to render.</param>
    /// <param name="context">The current request context.</param>
    /// <param name="localizer">An optional per-call localizer overriding endpoint and DI configuration.</param>
    /// <param name="statusSelector">An optional per-call status selector overriding contextual mapping.</param>
    /// <returns>The problem object result, also usable in a typed MVC action result.</returns>
    /// <exception cref="ArgumentNullException">The context is null.</exception>
    public static ObjectResult ToLocalizedProblemActionResult(
        this Error error, HttpContext context, IResultProblemDetailsLocalizer? localizer = null,
        Func<Error, int>? statusSelector = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        var status = (statusSelector ?? context.GetResultStatusSelector())(error);
        var selected = ResolveClientLocalizer(context, status, localizer);
        return selected is null
            ? (ObjectResult)error.ToProblemActionResult(_ => status)
            : new ObjectResult(LocalizeProblem(error, status, selected, GetCulture(context))) { StatusCode = status };
    }

    /// <summary>Explicitly localizes validation issue messages in a Minimal API problem.</summary>
    /// <param name="validationErrors">The original validation issues.</param>
    /// <param name="context">The current request context.</param>
    /// <param name="localizer">An optional per-call localizer overriding endpoint and DI configuration.</param>
    /// <returns>The original 400 problem shape with localized messages where supplied.</returns>
    /// <exception cref="ArgumentNullException">The validation errors or context is null.</exception>
    public static IResult ToLocalizedProblemHttpResult(
        this ValidationErrors validationErrors, HttpContext context, IResultProblemDetailsLocalizer? localizer = null)
    {
        ArgumentNullException.ThrowIfNull(validationErrors);
        ArgumentNullException.ThrowIfNull(context);
        var selected = ResolveLocalizer(context, localizer);
        return (selected is null ? validationErrors
            : LocalizeValidation(validationErrors, selected, GetCulture(context))).ToProblemHttpResult();
    }

    /// <summary>Explicitly localizes validation issue messages in an MVC problem.</summary>
    /// <param name="validationErrors">The original validation issues.</param>
    /// <param name="context">The current request context.</param>
    /// <param name="localizer">An optional per-call localizer overriding endpoint and DI configuration.</param>
    /// <returns>The original 400 object result with localized messages where supplied.</returns>
    /// <exception cref="ArgumentNullException">The validation errors or context is null.</exception>
    public static ObjectResult ToLocalizedProblemActionResult(
        this ValidationErrors validationErrors, HttpContext context, IResultProblemDetailsLocalizer? localizer = null)
    {
        ArgumentNullException.ThrowIfNull(validationErrors);
        ArgumentNullException.ThrowIfNull(context);
        var selected = ResolveLocalizer(context, localizer);
        return (ObjectResult)(selected is null ? validationErrors
            : LocalizeValidation(validationErrors, selected, GetCulture(context))).ToProblemActionResult();
    }

    private static IResultProblemDetailsLocalizer? ResolveClientLocalizer(
        HttpContext context, int status, IResultProblemDetailsLocalizer? localizer)
        => status is >= 400 and < 500 ? ResolveLocalizer(context, localizer) : null;

    private static IResultProblemDetailsLocalizer? ResolveLocalizer(
        HttpContext context, IResultProblemDetailsLocalizer? localizer)
        => localizer ?? context.GetEndpoint()?.Metadata.GetMetadata<IResultProblemDetailsLocalizer>()
            ?? context.RequestServices?.GetService<IResultProblemDetailsLocalizer>();

    private static CultureInfo GetCulture(HttpContext context)
        => CultureInfo.ReadOnly(context.Features.Get<IRequestCultureFeature>()?.RequestCulture.UICulture
            ?? CultureInfo.CurrentUICulture);

    private static ProblemDetails LocalizeProblem(
        Error error, int status, IResultProblemDetailsLocalizer localizer, CultureInfo culture)
    {
        var text = localizer.LocalizeProblem(error.Code, error.Type, status, culture);
        var problem = ResultProblemDetails.Create(error, status);
        if (!string.IsNullOrWhiteSpace(text.Title))
        {
            problem.Title = text.Title;
        }

        // Opt-in translation never falls back to the raw error message.
        problem.Detail = string.IsNullOrWhiteSpace(text.Detail) ? null : text.Detail;
        return problem;
    }

    private static ValidationErrors LocalizeValidation(
        ValidationErrors errors, IResultProblemDetailsLocalizer localizer, CultureInfo culture)
    {
        var issues = new ValidationIssue[errors.Issues.Count];
        for (var index = 0; index < issues.Length; index++)
        {
            var issue = errors.Issues[index];
            var message = string.IsNullOrWhiteSpace(issue.Code)
                ? null
                : localizer.LocalizeValidationMessage(issue.Code, culture);
            issues[index] = string.IsNullOrWhiteSpace(message) ? issue : issue with { Message = message };
        }

        return new ValidationErrors(issues);
    }
}
