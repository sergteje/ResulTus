// Copyright (c) ResulTus. All rights reserved.

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;

namespace ResulTus.AspNetCore;

/// <summary>Opt-in response metadata for Minimal API handlers that return converted results.</summary>
/// <remarks>
/// This describes responses for API explorers without installing an endpoint filter or changing
/// conversion. Explicit or inferred native response metadata for a status takes precedence.
/// Use native <c>ProducesValidationProblem()</c> for the validation schema (including the errors map).
/// </remarks>
public static class ResultEndpointMetadataExtensions
{
    /// <summary>Describes a JSON success body and the explicitly selected ProblemDetails statuses.</summary>
    /// <typeparam name="TSuccess">The serialized success payload type, not a result wrapper.</typeparam>
    /// <param name="builder">The mapped route.</param>
    /// <param name="successStatusCode">The documented 2xx success status, excluding 204 and 205.</param>
    /// <param name="problemStatusCodes">Only the 4xx or 5xx statuses the endpoint may return.</param>
    /// <returns>The same builder for chaining.</returns>
    /// <exception cref="ArgumentNullException">The builder or status array is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A status is outside the documented range.</exception>
    public static RouteHandlerBuilder ProducesResult<TSuccess>(
        this RouteHandlerBuilder builder,
        int successStatusCode,
        params int[] problemStatusCodes)
        => AddMetadata(builder, typeof(TSuccess), successStatusCode, problemStatusCodes);

    /// <summary>Describes a bodyless success and the explicitly selected ProblemDetails statuses.</summary>
    /// <param name="builder">The mapped route.</param>
    /// <param name="successStatusCode">The documented 2xx success status.</param>
    /// <param name="problemStatusCodes">Only the 4xx or 5xx statuses the endpoint may return.</param>
    /// <returns>The same builder for chaining.</returns>
    /// <exception cref="ArgumentNullException">The builder or status array is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A status is outside the documented range.</exception>
    public static RouteHandlerBuilder ProducesResult(
        this RouteHandlerBuilder builder,
        int successStatusCode,
        params int[] problemStatusCodes)
        => AddMetadata(builder, typeof(void), successStatusCode, problemStatusCodes);

    private static RouteHandlerBuilder AddMetadata(
        RouteHandlerBuilder builder,
        Type successType,
        int successStatusCode,
        int[] problemStatusCodes)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(problemStatusCodes);
        if (successStatusCode is < 200 or > 299
            || successType != typeof(void) && successStatusCode is 204 or 205)
        {
            throw new ArgumentOutOfRangeException(nameof(successStatusCode));
        }

        // Capture the declared statuses now, not a mutable caller-owned array at endpoint build time.
        var metadata = new List<ProducesResponseTypeMetadata>
        {
            new(successStatusCode, successType, successType == typeof(void) ? [] : ["application/json"]),
        };
        foreach (var statusCode in problemStatusCodes)
        {
            if (statusCode is < 400 or > 599)
            {
                throw new ArgumentOutOfRangeException(nameof(problemStatusCodes));
            }

            metadata.Add(new ProducesResponseTypeMetadata(statusCode, typeof(ProblemDetails), ["application/problem+json"]));
        }

        // Reserve explicitly documented statuses before either helper's final convention,
        // so catalog declarations never supersede them regardless of registration order.
        var reservation = new ExplicitProblemStatuses(metadata.Where(item => item.StatusCode >= 400)
            .Select(item => item.StatusCode).ToArray());
        builder.Add(endpoint => endpoint.Metadata.Add(reservation));

        // After the ordinary conventions, including native Produces and ProducesValidationProblem.
        builder.Finally(endpoint =>
        {
            foreach (var response in metadata)
            {
                if (!endpoint.Metadata.OfType<IProducesResponseTypeMetadata>().Any(existing => existing.StatusCode == response.StatusCode))
                {
                    endpoint.Metadata.Add(response);
                }
            }

            endpoint.Metadata.Remove(reservation);
        });
        return builder;
    }

    internal static bool HasExplicitProblemStatus(EndpointBuilder endpoint, int statusCode)
        => endpoint.Metadata.OfType<ExplicitProblemStatuses>()
            .Any(reservation => reservation.StatusCodes.Contains(statusCode));

    private sealed record ExplicitProblemStatuses(int[] StatusCodes);
}
