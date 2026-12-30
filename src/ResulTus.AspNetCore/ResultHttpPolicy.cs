// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.AspNetCore;

/// <summary>Immutable, explicitly configured HTTP error-status rules.</summary>
/// <remarks>
/// Rules match an error code using ordinal equality before consulting its error type.
/// A missing rule is not an error and lets the caller consult the next policy.
/// Only 4xx and 5xx statuses are accepted; success and validation shapes remain the responsibility
/// of the existing adapters. The policy does not alter ProblemDetails redaction.
/// </remarks>
public sealed class ResultHttpPolicy
{
    private readonly Dictionary<string, int> _codeStatuses = new(StringComparer.Ordinal);
    private readonly Dictionary<ErrorType, int> _typeStatuses = new();

    /// <summary>Creates a policy by copying the explicitly supplied mappings.</summary>
    /// <param name="codeStatuses">Optional error-code rules; each code must be nonblank and unique.</param>
    /// <param name="typeStatuses">Optional error-type rules; each defined error category may occur once.</param>
    /// <exception cref="ArgumentException">A rule key is invalid or duplicated.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A status is not in the 400–599 range.</exception>
    public ResultHttpPolicy(
        IEnumerable<KeyValuePair<string, int>>? codeStatuses = null,
        IEnumerable<KeyValuePair<ErrorType, int>>? typeStatuses = null)
    {
        if (codeStatuses is not null)
        {
            foreach (var (code, status) in codeStatuses)
            {
                ValidateStatus(status, nameof(codeStatuses));
                if (string.IsNullOrWhiteSpace(code) || !_codeStatuses.TryAdd(code, status))
                {
                    throw new ArgumentException("Error code rules must be nonblank and unique.", nameof(codeStatuses));
                }
            }
        }

        if (typeStatuses is not null)
        {
            foreach (var (type, status) in typeStatuses)
            {
                ValidateStatus(status, nameof(typeStatuses));
                if (type == ErrorType.None || !Enum.IsDefined(type) || !_typeStatuses.TryAdd(type, status))
                {
                    throw new ArgumentException("Error type rules must be defined error categories and unique.", nameof(typeStatuses));
                }
            }
        }
    }

    /// <summary>Looks for an exact code rule, then an error-type rule, without applying a fallback.</summary>
    /// <param name="error">The error to map.</param>
    /// <param name="statusCode">The configured status when a rule matches; otherwise zero.</param>
    /// <returns>Whether a rule matched.</returns>
    public bool TryGetStatusCode(Error error, out int statusCode)
        => TryGetStatusCode(error.Code, error.Type, out statusCode);

    internal bool TryGetStatusCode(string code, ErrorType type, out int statusCode)
        => _codeStatuses.TryGetValue(code, out statusCode)
            || _typeStatuses.TryGetValue(type, out statusCode);

    private static void ValidateStatus(int status, string parameter)
    {
        if (status is < 400 or > 599)
        {
            throw new ArgumentOutOfRangeException(parameter, "An HTTP error status must be between 400 and 599.");
        }
    }
}
