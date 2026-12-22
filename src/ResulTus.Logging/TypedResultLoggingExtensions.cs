// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.Logging;

namespace ResulTus.Logging;

/// <summary>
/// Logging extensions for the typed <see cref="Result{TSuccess, TError}"/> tier.
/// </summary>
/// <remarks>
/// The typed tier does not carry an <see cref="Error"/>, so a failure is projected with
/// <c>Func&lt;TError, Error&gt;</c> before it is logged. The projector is never invoked on success,
/// and every method returns the same typed result so a log call composes inside a chain. The
/// structured fields, disabled-level short-circuit and custom message behavior are the same as in
/// <see cref="ResultLoggingExtensions"/>.
/// </remarks>
public static class TypedResultLoggingExtensions
{
    /// <summary>
    /// Logs a successful typed result at <see cref="LogLevel.Debug"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="result">The result to log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects a typed error to an <see cref="Error"/>; never invoked on success.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The same <paramref name="result"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static Result<TSuccess, TError> LogSuccess<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);

        if (!result.IsSuccess)
        {
            return result;
        }

        ResultLoggingExtensions.Write(
            logger,
            LogLevel.Debug,
            true,
            default,
            typeof(TSuccess).Name,
            message);
        return result;
    }

    /// <summary>
    /// Logs a failed typed result at <see cref="LogLevel.Error"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="result">The result to log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The same <paramref name="result"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static Result<TSuccess, TError> LogFailure<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
        => LogFailureAt(result, logger, errorSelector, LogLevel.Error, message);

    /// <summary>
    /// Logs a failed typed result at <see cref="LogLevel.Error"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="result">The result to log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The same <paramref name="result"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static Result<TSuccess, TError> LogError<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
        => LogFailureAt(result, logger, errorSelector, LogLevel.Error, message);

    /// <summary>
    /// Logs a failed typed result at <see cref="LogLevel.Warning"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="result">The result to log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The same <paramref name="result"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static Result<TSuccess, TError> LogWarning<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
        => LogFailureAt(result, logger, errorSelector, LogLevel.Warning, message);

    /// <summary>
    /// Logs a failed typed result at <see cref="LogLevel.Information"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="result">The result to log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The same <paramref name="result"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static Result<TSuccess, TError> LogInformation<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
        => LogFailureAt(result, logger, errorSelector, LogLevel.Information, message);

    /// <summary>
    /// Logs a typed result once, at the level its outcome implies: <see cref="LogLevel.Debug"/> on
    /// success, <see cref="LogLevel.Error"/> on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="result">The result to log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects a typed error to an <see cref="Error"/>; never invoked on success.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The same <paramref name="result"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static Result<TSuccess, TError> LogAll<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);

        if (result.IsSuccess)
        {
            ResultLoggingExtensions.Write(
                logger,
                LogLevel.Debug,
                true,
                default,
                typeof(TSuccess).Name,
                message);
            return result;
        }

        result.TryGetError(out var error);
        ResultLoggingExtensions.Write(
            logger,
            LogLevel.Error,
            false,
            errorSelector(error!),
            typeof(TSuccess).Name,
            message);
        return result;
    }

    /// <summary>
    /// Logs a typed result once, choosing the failure level from the projected error.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="result">The result to log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects a typed error to an <see cref="Error"/>; never invoked on success.</param>
    /// <param name="levelSelector">Maps the projected error to a level; never invoked on success.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The same <paramref name="result"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/>, <paramref name="errorSelector"/> or <paramref name="levelSelector"/> is <c>null</c>.</exception>
    public static Result<TSuccess, TError> LogAll<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        ILogger logger,
        Func<TError, Error> errorSelector,
        Func<Error, LogLevel> levelSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(levelSelector);

        if (result.IsSuccess)
        {
            ResultLoggingExtensions.Write(
                logger,
                LogLevel.Debug,
                true,
                default,
                typeof(TSuccess).Name,
                message);
            return result;
        }

        result.TryGetError(out var error);
        var projected = errorSelector(error!);
        ResultLoggingExtensions.Write(
            logger,
            levelSelector(projected),
            false,
            projected,
            typeof(TSuccess).Name,
            message);
        return result;
    }

    private static Result<TSuccess, TError> LogFailureAt<TSuccess, TError>(
        Result<TSuccess, TError> result,
        ILogger logger,
        Func<TError, Error> errorSelector,
        LogLevel level,
        string? message)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);

        if (result.IsSuccess)
        {
            return result;
        }

        result.TryGetError(out var error);
        ResultLoggingExtensions.Write(
            logger,
            level,
            false,
            errorSelector(error!),
            typeof(TSuccess).Name,
            message);
        return result;
    }
}
