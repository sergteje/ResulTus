// Copyright (c) ResulTus. All rights reserved.

using System.Globalization;

namespace ResulTus.AspNetCore;

/// <summary>Optional localized text for an adapter-generated client problem.</summary>
/// <param name="Title">A safe localized title, or null to retain the canonical title.</param>
/// <param name="Detail">A safe localized detail, or null to omit it.</param>
public readonly record struct ResultProblemText(string? Title, string? Detail);

/// <summary>Provides explicit, safe ProblemDetails text independently of HTTP status mapping.</summary>
/// <remarks>
/// Only stable error identifiers and a read-only request culture are supplied. Do not treat
/// error codes as translation text or put sensitive data in them. A provider may implement its
/// own culture fallback; the library does not look up resources. Providers shared by endpoints
/// or registered as singletons must support concurrent requests.
/// </remarks>
public interface IResultProblemDetailsLocalizer
{
    /// <summary>Returns safe text for a client problem at its final HTTP status.</summary>
    /// <param name="code">The stable machine-readable error code, not its message.</param>
    /// <param name="errorType">The original error category.</param>
    /// <param name="statusCode">The final mapped HTTP client-error status.</param>
    /// <param name="culture">The request UI culture.</param>
    /// <returns>Localized text; null or whitespace members invoke the adapter's safe fallback.</returns>
    ResultProblemText LocalizeProblem(string code, ErrorType errorType, int statusCode, CultureInfo culture);

    /// <summary>Returns safe localized text for an explicitly projected validation issue code.</summary>
    /// <param name="code">The existing nonblank validation issue code.</param>
    /// <param name="culture">The request UI culture.</param>
    /// <returns>A localized message, or null/whitespace to retain the existing public validation message.</returns>
    string? LocalizeValidationMessage(string code, CultureInfo culture);
}
