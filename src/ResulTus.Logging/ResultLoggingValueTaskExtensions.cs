// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.Logging;

namespace ResulTus.Logging;

/// <summary>
/// Logging extensions for <see cref="ValueTask{TResult}"/> sources across the unit, generic and
/// typed result tiers.
/// </summary>
/// <remarks>
/// Each overload awaits the value task exactly once, logs through the matching synchronous
/// overload and returns the awaited result untouched. The same outcome, structured-field and
/// disabled-level rules apply as in <see cref="ResultLoggingExtensions"/>; typed results also take
/// a <c>Func&lt;TError, Error&gt;</c> projector that is never invoked on success.
/// </remarks>
public static class ResultLoggingValueTaskExtensions
{
    /// <summary>
    /// Awaits a value task producing a unit result and logs a success at <see cref="LogLevel.Debug"/>.
    /// </summary>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result> LogSuccessValueTaskAsync(
        this ValueTask<Result> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogSuccess(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a unit result and logs a failure at <see cref="LogLevel.Error"/>.
    /// </summary>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result> LogFailureValueTaskAsync(
        this ValueTask<Result> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogFailure(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a unit result and logs a failure at <see cref="LogLevel.Error"/>.
    /// </summary>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result> LogErrorValueTaskAsync(
        this ValueTask<Result> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogError(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a unit result and logs a failure at <see cref="LogLevel.Warning"/>.
    /// </summary>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result> LogWarningValueTaskAsync(
        this ValueTask<Result> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogWarning(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a unit result and logs a failure at
    /// <see cref="LogLevel.Information"/>.
    /// </summary>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result> LogInformationValueTaskAsync(
        this ValueTask<Result> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogInformation(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a unit result and logs it once, at the level its outcome implies.
    /// </summary>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result> LogAllValueTaskAsync(
        this ValueTask<Result> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogAll(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a unit result and logs it once, choosing the failure level from
    /// the error.
    /// </summary>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="levelSelector">Maps the error to a level; never invoked on success.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="levelSelector"/> is <c>null</c>.</exception>
    public static async ValueTask<Result> LogAllValueTaskAsync(
        this ValueTask<Result> task,
        ILogger logger,
        Func<Error, LogLevel> levelSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(levelSelector);

        return (await task.ConfigureAwait(false)).LogAll(logger, levelSelector, message);
    }

    /// <summary>
    /// Awaits a value task producing a generic result and logs a success at
    /// <see cref="LogLevel.Debug"/>.
    /// </summary>
    /// <typeparam name="T">The success value's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<T>> LogSuccessValueTaskAsync<T>(
        this ValueTask<Result<T>> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogSuccess(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a generic result and logs a failure at
    /// <see cref="LogLevel.Error"/>.
    /// </summary>
    /// <typeparam name="T">The success value's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<T>> LogFailureValueTaskAsync<T>(
        this ValueTask<Result<T>> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogFailure(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a generic result and logs a failure at
    /// <see cref="LogLevel.Error"/>.
    /// </summary>
    /// <typeparam name="T">The success value's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<T>> LogErrorValueTaskAsync<T>(
        this ValueTask<Result<T>> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogError(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a generic result and logs a failure at
    /// <see cref="LogLevel.Warning"/>.
    /// </summary>
    /// <typeparam name="T">The success value's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<T>> LogWarningValueTaskAsync<T>(
        this ValueTask<Result<T>> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogWarning(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a generic result and logs a failure at
    /// <see cref="LogLevel.Information"/>.
    /// </summary>
    /// <typeparam name="T">The success value's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<T>> LogInformationValueTaskAsync<T>(
        this ValueTask<Result<T>> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogInformation(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a generic result and logs it once, at the level its outcome
    /// implies.
    /// </summary>
    /// <typeparam name="T">The success value's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<T>> LogAllValueTaskAsync<T>(
        this ValueTask<Result<T>> task,
        ILogger logger,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return (await task.ConfigureAwait(false)).LogAll(logger, message);
    }

    /// <summary>
    /// Awaits a value task producing a generic result and logs it once, choosing the failure level
    /// from the error.
    /// </summary>
    /// <typeparam name="T">The success value's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="levelSelector">Maps the error to a level; never invoked on success.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="levelSelector"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<T>> LogAllValueTaskAsync<T>(
        this ValueTask<Result<T>> task,
        ILogger logger,
        Func<Error, LogLevel> levelSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(levelSelector);

        return (await task.ConfigureAwait(false)).LogAll(logger, levelSelector, message);
    }

    /// <summary>
    /// Awaits a value task producing a typed result and logs a success at
    /// <see cref="LogLevel.Debug"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects a typed error to an <see cref="Error"/>; never invoked on success.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<TSuccess, TError>> LogSuccessValueTaskAsync<TSuccess, TError>(
        this ValueTask<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);

        return (await task.ConfigureAwait(false)).LogSuccess(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a value task producing a typed result and logs a failure at
    /// <see cref="LogLevel.Error"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<TSuccess, TError>> LogFailureValueTaskAsync<TSuccess, TError>(
        this ValueTask<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);

        return (await task.ConfigureAwait(false)).LogFailure(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a value task producing a typed result and logs a failure at
    /// <see cref="LogLevel.Error"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<TSuccess, TError>> LogErrorValueTaskAsync<TSuccess, TError>(
        this ValueTask<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);

        return (await task.ConfigureAwait(false)).LogError(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a value task producing a typed result and logs a failure at
    /// <see cref="LogLevel.Warning"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<TSuccess, TError>> LogWarningValueTaskAsync<TSuccess, TError>(
        this ValueTask<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);

        return (await task.ConfigureAwait(false)).LogWarning(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a value task producing a typed result and logs a failure at
    /// <see cref="LogLevel.Information"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<TSuccess, TError>> LogInformationValueTaskAsync<TSuccess, TError>(
        this ValueTask<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);

        return (await task.ConfigureAwait(false)).LogInformation(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a value task producing a typed result and logs it once, at the level its outcome
    /// implies.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects a typed error to an <see cref="Error"/>; never invoked on success.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<TSuccess, TError>> LogAllValueTaskAsync<TSuccess, TError>(
        this ValueTask<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);

        return (await task.ConfigureAwait(false)).LogAll(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a value task producing a typed result and logs it once, choosing the failure level
    /// from the projected error.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The value task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects a typed error to an <see cref="Error"/>; never invoked on success.</param>
    /// <param name="levelSelector">Maps the projected error to a level; never invoked on success.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/>, <paramref name="errorSelector"/> or <paramref name="levelSelector"/> is <c>null</c>.</exception>
    public static async ValueTask<Result<TSuccess, TError>> LogAllValueTaskAsync<TSuccess, TError>(
        this ValueTask<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        Func<Error, LogLevel> levelSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(levelSelector);

        return (await task.ConfigureAwait(false)).LogAll(logger, errorSelector, levelSelector, message);
    }
}
