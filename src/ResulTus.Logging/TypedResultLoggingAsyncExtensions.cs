// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.Logging;

namespace ResulTus.Logging;

/// <summary>
/// Asynchronous logging extensions for typed results returned as <see cref="Task{TResult}"/>.
/// </summary>
/// <remarks>
/// Each overload awaits the task exactly once, logs through the matching synchronous typed
/// overload and returns the awaited typed result. The projector and selector rules are the same as
/// in <see cref="TypedResultLoggingExtensions"/>.
/// </remarks>
public static class TypedResultLoggingAsyncExtensions
{
    /// <summary>
    /// Awaits a task producing a typed result and logs a success at <see cref="LogLevel.Debug"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects a typed error to an <see cref="Error"/>; never invoked on success.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="task"/>, <paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async Task<Result<TSuccess, TError>> LogSuccessAsync<TSuccess, TError>(
        this Task<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(task);

        return (await task.ConfigureAwait(false)).LogSuccess(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a task producing a typed result and logs a failure at <see cref="LogLevel.Error"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="task"/>, <paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async Task<Result<TSuccess, TError>> LogFailureAsync<TSuccess, TError>(
        this Task<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(task);

        return (await task.ConfigureAwait(false)).LogFailure(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a task producing a typed result and logs a failure at <see cref="LogLevel.Error"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="task"/>, <paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async Task<Result<TSuccess, TError>> LogErrorAsync<TSuccess, TError>(
        this Task<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(task);

        return (await task.ConfigureAwait(false)).LogError(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a task producing a typed result and logs a failure at <see cref="LogLevel.Warning"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="task"/>, <paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async Task<Result<TSuccess, TError>> LogWarningAsync<TSuccess, TError>(
        this Task<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(task);

        return (await task.ConfigureAwait(false)).LogWarning(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a task producing a typed result and logs a failure at
    /// <see cref="LogLevel.Information"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/>.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="task"/>, <paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async Task<Result<TSuccess, TError>> LogInformationAsync<TSuccess, TError>(
        this Task<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(task);

        return (await task.ConfigureAwait(false)).LogInformation(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a task producing a typed result and logs it once, at the level its outcome implies.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects a typed error to an <see cref="Error"/>; never invoked on success.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="task"/>, <paramref name="logger"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    public static async Task<Result<TSuccess, TError>> LogAllAsync<TSuccess, TError>(
        this Task<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(task);

        return (await task.ConfigureAwait(false)).LogAll(logger, errorSelector, message);
    }

    /// <summary>
    /// Awaits a task producing a typed result and logs it once, choosing the failure level from the
    /// projected error.
    /// </summary>
    /// <typeparam name="TSuccess">The success value's type.</typeparam>
    /// <typeparam name="TError">The typed error's type.</typeparam>
    /// <param name="task">The task to await and log.</param>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="errorSelector">Projects a typed error to an <see cref="Error"/>; never invoked on success.</param>
    /// <param name="levelSelector">Maps the projected error to a level; never invoked on success.</param>
    /// <param name="message">An optional message that replaces the default rendered text.</param>
    /// <returns>The awaited typed result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="task"/>, <paramref name="logger"/>, <paramref name="errorSelector"/> or <paramref name="levelSelector"/> is <c>null</c>.</exception>
    public static async Task<Result<TSuccess, TError>> LogAllAsync<TSuccess, TError>(
        this Task<Result<TSuccess, TError>> task,
        ILogger logger,
        Func<TError, Error> errorSelector,
        Func<Error, LogLevel> levelSelector,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(levelSelector);
        ArgumentNullException.ThrowIfNull(task);

        return (await task.ConfigureAwait(false)).LogAll(logger, errorSelector, levelSelector, message);
    }
}
