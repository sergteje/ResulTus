// Copyright (c) ResulTus. All rights reserved.

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.Extensions.DependencyInjection;

namespace ResulTus.AspNetCore;

/// <summary>Opt-in response metadata for explicitly selected Result error catalog entries.</summary>
public static class ResultErrorEndpointMetadataExtensions
{
    /// <summary>Documents the selected codes using the endpoint's configured contextual status policy.</summary>
    /// <param name="builder">The mapped route.</param>
    /// <param name="selectedErrors">The explicitly selected code and error type pairs.</param>
    /// <returns>The same builder for chaining.</returns>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="ArgumentException">A selected code or type is invalid or conflicting.</exception>
    /// <remarks>
    /// Uses endpoint, application and default mapping precedence. Only previously undeclared
    /// error statuses receive ProblemDetails and <see cref="ResultErrorResponseMetadata"/> metadata.
    /// Native responses and explicitly declared <c>ProducesResult</c> statuses take precedence.
    /// Use native <c>ProducesValidationProblem</c> for structured validation and manual metadata
    /// for any custom per-call status selector. No error objects are created and runtime
    /// conversions, handler behavior and OpenAPI tooling are not changed.
    /// </remarks>
    public static RouteHandlerBuilder ProducesResultErrors(this RouteHandlerBuilder builder,
        IEnumerable<(string Code, ErrorType Type)> selectedErrors)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(selectedErrors);
        var selected = new Dictionary<string, ErrorType>(StringComparer.Ordinal);
        foreach (var (code, type) in selectedErrors)
        {
            AddSelection(selected, code, type);
        }

        // Copy caller-owned input now. Gather all declarations before emitting any responses,
        // so repeated helper calls have deterministic union and conflict behavior.
        var declaration = new Selection(selected);
        builder.Add(endpoint => endpoint.Metadata.Add(declaration));
        builder.Finally(AddSelectedErrors);
        return builder;
    }

    private static void AddSelectedErrors(EndpointBuilder endpoint)
    {
        var declarations = endpoint.Metadata.OfType<Selection>().ToArray();
        if (declarations.Length == 0)
        {
            return;
        }

        var selected = new Dictionary<string, ErrorType>(StringComparer.Ordinal);
        foreach (var declaration in declarations)
        {
            foreach (var (code, type) in declaration.Entries)
            {
                AddSelection(selected, code, type);
            }
        }

        var policy = endpoint.Metadata.OfType<ResultHttpPolicy>().LastOrDefault();
        var global = endpoint.ApplicationServices?.GetService<ResultHttpPolicy>();
        foreach (var group in selected.GroupBy(entry => ResultHttpPolicyExtensions.ResolveStatusCode(
                     entry.Key, entry.Value, policy, global)).OrderBy(group => group.Key))
        {
            var statusCode = group.Key;
            if (ResultEndpointMetadataExtensions.HasExplicitProblemStatus(endpoint, statusCode)
                || endpoint.Metadata.OfType<IProducesResponseTypeMetadata>().Any(item => item.StatusCode == statusCode)
                || endpoint.Metadata.OfType<IApiResponseMetadataProvider>().Any(item => item.StatusCode == statusCode))
            {
                continue;
            }

            endpoint.Metadata.Add(new ProducesResponseTypeMetadata(statusCode, typeof(ProblemDetails),
                ["application/problem+json"]));
            endpoint.Metadata.Add(new ResultErrorResponseMetadata(statusCode,
                group.Select(entry => entry.Key).Order(StringComparer.Ordinal)));
        }

        foreach (var declaration in declarations)
        {
            endpoint.Metadata.Remove(declaration);
        }
    }

    private static void AddSelection(Dictionary<string, ErrorType> selected, string code, ErrorType type)
    {
        if (string.IsNullOrWhiteSpace(code) || type == ErrorType.None || !Enum.IsDefined(type))
        {
            throw new ArgumentException("Selected error codes must be nonblank and types must be defined error categories.",
                "selectedErrors");
        }

        if (selected.TryGetValue(code, out var existing) && existing != type)
        {
            throw new ArgumentException("A selected error code has conflicting error categories.", "selectedErrors");
        }

        selected[code] = type;
    }

    private sealed record Selection(Dictionary<string, ErrorType> Entries);
}
