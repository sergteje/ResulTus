// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.AspNetCore;

/// <summary>Explicitly selected error codes documented for one ProblemDetails response.</summary>
/// <remarks>
/// This is descriptive endpoint metadata, not an exhaustive enumeration of possible failures.
/// It contains no instance data, messages, templates or error objects.
/// </remarks>
public sealed class ResultErrorResponseMetadata
{
    internal ResultErrorResponseMetadata(int statusCode, IEnumerable<string> errorCodes)
    {
        StatusCode = statusCode;
        ErrorCodes = Array.AsReadOnly(errorCodes.ToArray());
    }

    /// <summary>The documented HTTP error status.</summary>
    public int StatusCode { get; }

    /// <summary>Distinct documented error codes, ordered using ordinal equality.</summary>
    public IReadOnlyList<string> ErrorCodes { get; }
}
