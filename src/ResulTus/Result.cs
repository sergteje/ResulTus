// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace ResulTus;

/// <summary>
/// A void-result type that represents either success or failure.
/// </summary>
/// <remarks>
/// Use <see cref="Success"/> for successful outcomes and <see cref="Failure(Error)"/>
/// for failures. Default value (<c>default(Result)</c>) is a failure with
/// <see cref="Error.None"/> as the underlying error.
/// </remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct Result : IResultOutcome
{
    private readonly byte _isSuccess;
    private readonly Error _error;

    /// <summary>
    /// Initializes a new <see cref="Result"/> with explicit success state and error.
    /// </summary>
    /// <param name="isSuccess">1 for success, 0 for failure.</param>
    /// <param name="error">The associated error (used only when <paramref name="isSuccess"/> is 0).</param>
    private Result(byte isSuccess, Error error)
    {
        _isSuccess = isSuccess;
        _error = error;
    }

    /// <summary>
    /// Gets a value indicating whether the result represents a successful outcome.
    /// </summary>
    public bool IsSuccess => _isSuccess == 1;

    /// <inheritdoc />
    public string ResultType => "Result";

    /// <summary>
    /// Gets a value indicating whether the result represents a failure.
    /// </summary>
    public bool IsFailure => _isSuccess == 0;

    /// <summary>
    /// Creates a successful <see cref="Result"/>.
    /// </summary>
    /// <returns>A <see cref="Result"/> with <see cref="IsSuccess"/> = <c>true</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result Success() => new Result(1, default);

    /// <summary>
    /// Creates a failed <see cref="Result"/> wrapping the specified error.
    /// </summary>
    /// <param name="error">The error to wrap.</param>
    /// <returns>A <see cref="Result"/> with <see cref="IsFailure"/> = <c>true</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result Failure(Error error) => new Result(0, error);

    /// <summary>
    /// Implicitly converts an <see cref="Error"/> into a failed <see cref="Result"/>.
    /// </summary>
    /// <param name="error">The error to wrap.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Result(Error error) => new Result(0, error);

    /// <summary>
    /// Matches the result state and invokes the appropriate function.
    /// </summary>
    /// <typeparam name="TResult">The type of the result value.</typeparam>
    /// <param name="onSuccess">Function invoked when the result is successful.</param>
    /// <param name="onFailure">Function invoked when the result is a failure, receiving the <see cref="Error"/>.</param>
    /// <returns>The value returned by the invoked function.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="onSuccess"/> or <paramref name="onFailure"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TResult Match<TResult>(Func<TResult> onSuccess, Func<Error, TResult> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return _isSuccess == 1 ? onSuccess() : onFailure(_error);
    }

    /// <summary>
    /// Deconstructs the result into its components.
    /// </summary>
    /// <param name="isSuccess">When this method returns, <c>true</c> if the result is successful; otherwise, <c>false</c>.</param>
    /// <param name="error">When this method returns, the <see cref="Error"/> (on failure) or <see cref="Error.None"/> (on success).</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Deconstruct(out bool isSuccess, out Error error)
    {
        isSuccess = _isSuccess == 1;
        error = _error;
    }

    /// <summary>
    /// Attempts to retrieve the error from a failed result.
    /// </summary>
    /// <param name="error">When this method returns, the <see cref="Error"/> if the result is a failure; otherwise, <see cref="Error.None"/>.</param>
    /// <returns><c>true</c> if the result is a failure; <c>false</c> if the result is successful.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetError(out Error error)
    {
        error = _error;
        return _isSuccess == 0;
    }

    /// <summary>
    /// Runs a value-producing delegate and captures a synchronous exception as a failed result.
    /// </summary>
    /// <typeparam name="T">The type of the value produced by <paramref name="action"/>.</typeparam>
    /// <param name="action">The delegate to run.</param>
    /// <returns>A success holding the produced value, or a failure holding <see cref="Error.FromException"/> of the thrown exception.</returns>
    /// <remarks>
    /// <see cref="OperationCanceledException"/> and its derived types are rethrown instead of captured, so
    /// cancellation keeps its normal control flow. No stack trace is captured.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The delegate threw a cancellation exception.</exception>
    public static Result<T> Try<T>(Func<T> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        try
        {
            return Result<T>.Success(action());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Result<T>.Failure(Error.FromException(exception));
        }
    }

    /// <summary>
    /// Runs a value-producing delegate and translates a synchronous exception into a failed result.
    /// </summary>
    /// <typeparam name="T">The type of the value produced by <paramref name="action"/>.</typeparam>
    /// <param name="action">The delegate to run.</param>
    /// <param name="map">Function translating the thrown exception into the error. Never invoked on success.</param>
    /// <returns>A success holding the produced value, or a failure holding the mapped error.</returns>
    /// <remarks>
    /// <see cref="OperationCanceledException"/> and its derived types are rethrown instead of mapped, so
    /// cancellation keeps its normal control flow.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> or <paramref name="map"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The delegate threw a cancellation exception.</exception>
    public static Result<T> Try<T>(Func<T> action, Func<Exception, Error> map)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(map);

        try
        {
            return Result<T>.Success(action());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Result<T>.Failure(map(exception));
        }
    }

    /// <summary>
    /// Runs a unit delegate and captures a synchronous exception as a failed result.
    /// </summary>
    /// <param name="action">The delegate to run.</param>
    /// <returns>A successful unit result, or a failure holding <see cref="Error.FromException"/> of the thrown exception.</returns>
    /// <remarks>
    /// <see cref="OperationCanceledException"/> and its derived types are rethrown instead of captured, so
    /// cancellation keeps its normal control flow. No stack trace is captured.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The delegate threw a cancellation exception.</exception>
    public static Result Try(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        try
        {
            action();
            return Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Failure(Error.FromException(exception));
        }
    }

    /// <summary>
    /// Runs a unit delegate and translates a synchronous exception into a failed result.
    /// </summary>
    /// <param name="action">The delegate to run.</param>
    /// <param name="map">Function translating the thrown exception into the error. Never invoked on success.</param>
    /// <returns>A successful unit result, or a failure holding the mapped error.</returns>
    /// <remarks>
    /// <see cref="OperationCanceledException"/> and its derived types are rethrown instead of mapped, so
    /// cancellation keeps its normal control flow.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> or <paramref name="map"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The delegate threw a cancellation exception.</exception>
    public static Result Try(Action action, Func<Exception, Error> map)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(map);

        try
        {
            action();
            return Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Failure(map(exception));
        }
    }

    /// <summary>
    /// Runs an asynchronous value-producing delegate and captures a non-cancellation exception as a
    /// failed result.
    /// </summary>
    /// <typeparam name="T">The type of the value produced by <paramref name="action"/>.</typeparam>
    /// <param name="action">The asynchronous delegate to run. It receives <paramref name="cancellationToken"/>.</param>
    /// <param name="cancellationToken">Token checked before the delegate runs and passed to it.</param>
    /// <returns>
    /// A success holding the produced value, or a failure holding
    /// <see cref="Error.FromException"/> of the thrown exception.
    /// </returns>
    /// <remarks>
    /// <see cref="OperationCanceledException"/> and its derived types are rethrown instead of captured,
    /// so cancellation keeps its normal control flow across the asynchronous boundary too. No stack
    /// trace is captured.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was already cancelled, or the delegate threw a cancellation
    /// exception.
    /// </exception>
    public static async Task<Result<T>> TryAsync<T>(
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return Result<T>.Success(await action(cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Result<T>.Failure(Error.FromException(exception));
        }
    }

    /// <summary>
    /// Runs an asynchronous value-producing delegate and translates a non-cancellation exception into
    /// a failed result through <paramref name="map"/>.
    /// </summary>
    /// <typeparam name="T">The type of the value produced by <paramref name="action"/>.</typeparam>
    /// <param name="action">The asynchronous delegate to run. It receives <paramref name="cancellationToken"/>.</param>
    /// <param name="map">
    /// Builds the <see cref="Error"/> for an exception thrown by <paramref name="action"/>. It receives
    /// the original exception instance.
    /// </param>
    /// <param name="cancellationToken">Token checked before the delegate runs and passed to it.</param>
    /// <returns>
    /// A success holding the produced value, or a failure holding the error <paramref name="map"/>
    /// returned for the thrown exception.
    /// </returns>
    /// <remarks>
    /// <see cref="OperationCanceledException"/> and its derived types are rethrown instead of being
    /// mapped, so cancellation keeps its normal control flow across the asynchronous boundary too.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="action"/> or <paramref name="map"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was already cancelled, or the delegate threw a cancellation
    /// exception.
    /// </exception>
    public static async Task<Result<T>> TryAsync<T>(
        Func<CancellationToken, Task<T>> action,
        Func<Exception, Error> map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(map);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return Result<T>.Success(await action(cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Result<T>.Failure(map(exception));
        }
    }

    /// <summary>
    /// Runs an asynchronous unit delegate and captures a non-cancellation exception as a failed
    /// result.
    /// </summary>
    /// <param name="action">The asynchronous delegate to run. It receives <paramref name="cancellationToken"/>.</param>
    /// <param name="cancellationToken">Token checked before the delegate runs and passed to it.</param>
    /// <returns>
    /// A successful unit result, or a failure holding <see cref="Error.FromException"/> of the thrown
    /// exception.
    /// </returns>
    /// <remarks>
    /// <see cref="OperationCanceledException"/> and its derived types are rethrown instead of captured,
    /// so cancellation keeps its normal control flow across the asynchronous boundary too. No stack
    /// trace is captured.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was already cancelled, or the delegate threw a cancellation
    /// exception.
    /// </exception>
    public static async Task<Result> TryAsync(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await action(cancellationToken).ConfigureAwait(false);
            return Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Failure(Error.FromException(exception));
        }
    }

    /// <summary>
    /// Runs an asynchronous unit delegate and translates a non-cancellation exception into a failed
    /// result through <paramref name="map"/>.
    /// </summary>
    /// <param name="action">The asynchronous delegate to run. It receives <paramref name="cancellationToken"/>.</param>
    /// <param name="map">
    /// Builds the <see cref="Error"/> for an exception thrown by <paramref name="action"/>. It receives
    /// the original exception instance.
    /// </param>
    /// <param name="cancellationToken">Token checked before the delegate runs and passed to it.</param>
    /// <returns>
    /// A successful unit result, or a failure holding the error <paramref name="map"/> returned for the
    /// thrown exception.
    /// </returns>
    /// <remarks>
    /// <see cref="OperationCanceledException"/> and its derived types are rethrown instead of being
    /// mapped, so cancellation keeps its normal control flow across the asynchronous boundary too.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="action"/> or <paramref name="map"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was already cancelled, or the delegate threw a cancellation
    /// exception.
    /// </exception>
    public static async Task<Result> TryAsync(
        Func<CancellationToken, Task> action,
        Func<Exception, Error> map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(map);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await action(cancellationToken).ConfigureAwait(false);
            return Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Failure(map(exception));
        }
    }

    /// <summary>Runs a result-returning asynchronous delegate without wrapping its result.</summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="action">The result-returning delegate, called with the supplied token.</param>
    /// <param name="map">Maps the original non-cancellation exception to an error.</param>
    /// <param name="cancellationToken">Token checked before invocation and passed to the delegate.</param>
    /// <returns>The action's unchanged result, or the failure created by the exception mapper.</returns>
    /// <exception cref="ArgumentNullException">The action or mapper is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation before invocation or from the delegate.</exception>
    public static async Task<Result<T>> TryResultAsync<T>(
        Func<CancellationToken, Task<Result<T>>> action,
        Func<Exception, Error> map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(map);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return await action(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Result<T>.Failure(map(exception));
        }
    }

    /// <summary>Runs a result-returning asynchronous delegate without wrapping its result.</summary>
    /// <param name="action">The result-returning delegate, called with the supplied token.</param>
    /// <param name="map">Maps the original non-cancellation exception to an error.</param>
    /// <param name="cancellationToken">Token checked before invocation and passed to the delegate.</param>
    /// <returns>The action's unchanged result, or the failure created by the exception mapper.</returns>
    /// <exception cref="ArgumentNullException">The action or mapper is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation before invocation or from the delegate.</exception>
    public static async Task<Result> TryResultAsync(
        Func<CancellationToken, Task<Result>> action,
        Func<Exception, Error> map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(map);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return await action(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Failure(map(exception));
        }
    }

    /// <summary>Runs a result-returning asynchronous delegate without wrapping its result.</summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="action">The result-returning delegate, called with the supplied token.</param>
    /// <param name="map">Maps the original non-cancellation exception to an error.</param>
    /// <param name="cancellationToken">Token checked before invocation and passed to the delegate.</param>
    /// <returns>The action's unchanged result, or the failure created by the exception mapper.</returns>
    /// <exception cref="ArgumentNullException">The action or mapper is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation before invocation or from the delegate.</exception>
    public static async ValueTask<Result<T>> TryResultValueTaskAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> action,
        Func<Exception, Error> map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(map);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return await action(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Result<T>.Failure(map(exception));
        }
    }

    /// <summary>Runs a result-returning asynchronous delegate without wrapping its result.</summary>
    /// <param name="action">The result-returning delegate, called with the supplied token.</param>
    /// <param name="map">Maps the original non-cancellation exception to an error.</param>
    /// <param name="cancellationToken">Token checked before invocation and passed to the delegate.</param>
    /// <returns>The action's unchanged result, or the failure created by the exception mapper.</returns>
    /// <exception cref="ArgumentNullException">The action or mapper is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation before invocation or from the delegate.</exception>
    public static async ValueTask<Result> TryResultValueTaskAsync(
        Func<CancellationToken, ValueTask<Result>> action,
        Func<Exception, Error> map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(map);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return await action(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Failure(map(exception));
        }
    }

    /// <summary>
    /// Runs a <see cref="ValueTask{TResult}"/>-returning delegate and captures a non-cancellation
    /// exception as a failed result.
    /// </summary>
    /// <typeparam name="T">The type of the value produced by <paramref name="action"/>.</typeparam>
    /// <param name="action">The asynchronous delegate to run. It receives <paramref name="cancellationToken"/>.</param>
    /// <param name="cancellationToken">Token checked before the delegate runs and passed to it.</param>
    /// <returns>
    /// A success holding the produced value, or a failure holding
    /// <see cref="Error.FromException"/> of the thrown exception.
    /// </returns>
    /// <remarks>
    /// This is the allocation-free counterpart of
    /// <see cref="TryAsync{T}(Func{CancellationToken, Task{T}}, CancellationToken)"/>: use it when the
    /// delegate usually completes synchronously. Cancellation is rethrown exactly as in the task tier.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was already cancelled, or the delegate threw a cancellation
    /// exception.
    /// </exception>
    public static async ValueTask<Result<T>> TryValueTaskAsync<T>(
        Func<CancellationToken, ValueTask<T>> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return Result<T>.Success(await action(cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Result<T>.Failure(Error.FromException(exception));
        }
    }

    /// <summary>
    /// Runs a <see cref="ValueTask{TResult}"/>-returning delegate and translates a non-cancellation
    /// exception into a failed result through <paramref name="map"/>.
    /// </summary>
    /// <typeparam name="T">The type of the value produced by <paramref name="action"/>.</typeparam>
    /// <param name="action">The asynchronous delegate to run. It receives <paramref name="cancellationToken"/>.</param>
    /// <param name="map">
    /// Builds the <see cref="Error"/> for an exception thrown by <paramref name="action"/>. It receives
    /// the original exception instance.
    /// </param>
    /// <param name="cancellationToken">Token checked before the delegate runs and passed to it.</param>
    /// <returns>
    /// A success holding the produced value, or a failure holding the error <paramref name="map"/>
    /// returned for the thrown exception.
    /// </returns>
    /// <remarks>
    /// This is the allocation-free counterpart of
    /// <see cref="TryAsync{T}(Func{CancellationToken, Task{T}}, Func{Exception, Error}, CancellationToken)"/>.
    /// Cancellation is rethrown exactly as in the task tier and never reaches <paramref name="map"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="action"/> or <paramref name="map"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was already cancelled, or the delegate threw a cancellation
    /// exception.
    /// </exception>
    public static async ValueTask<Result<T>> TryValueTaskAsync<T>(
        Func<CancellationToken, ValueTask<T>> action,
        Func<Exception, Error> map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(map);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return Result<T>.Success(await action(cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Result<T>.Failure(map(exception));
        }
    }

    /// <summary>
    /// Runs a unit <see cref="ValueTask"/>-returning delegate and captures a non-cancellation
    /// exception as a failed result.
    /// </summary>
    /// <param name="action">The asynchronous delegate to run. It receives <paramref name="cancellationToken"/>.</param>
    /// <param name="cancellationToken">Token checked before the delegate runs and passed to it.</param>
    /// <returns>
    /// A successful unit result, or a failure holding <see cref="Error.FromException"/> of the thrown
    /// exception.
    /// </returns>
    /// <remarks>
    /// This is the allocation-free counterpart of
    /// <see cref="TryAsync(Func{CancellationToken, Task}, CancellationToken)"/>. Cancellation is
    /// rethrown exactly as in the task tier.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was already cancelled, or the delegate threw a cancellation
    /// exception.
    /// </exception>
    public static async ValueTask<Result> TryValueTaskAsync(
        Func<CancellationToken, ValueTask> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await action(cancellationToken).ConfigureAwait(false);
            return Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Failure(Error.FromException(exception));
        }
    }

    /// <summary>
    /// Runs a unit <see cref="ValueTask"/>-returning delegate and translates a non-cancellation
    /// exception into a failed result through <paramref name="map"/>.
    /// </summary>
    /// <param name="action">The asynchronous delegate to run. It receives <paramref name="cancellationToken"/>.</param>
    /// <param name="map">
    /// Builds the <see cref="Error"/> for an exception thrown by <paramref name="action"/>. It receives
    /// the original exception instance.
    /// </param>
    /// <param name="cancellationToken">Token checked before the delegate runs and passed to it.</param>
    /// <returns>
    /// A successful unit result, or a failure holding the error <paramref name="map"/> returned for the
    /// thrown exception.
    /// </returns>
    /// <remarks>
    /// This is the allocation-free counterpart of
    /// <see cref="TryAsync(Func{CancellationToken, Task}, Func{Exception, Error}, CancellationToken)"/>.
    /// Cancellation is rethrown exactly as in the task tier and never reaches <paramref name="map"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="action"/> or <paramref name="map"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was already cancelled, or the delegate threw a cancellation
    /// exception.
    /// </exception>
    public static async ValueTask<Result> TryValueTaskAsync(
        Func<CancellationToken, ValueTask> action,
        Func<Exception, Error> map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(map);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await action(cancellationToken).ConfigureAwait(false);
            return Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Failure(map(exception));
        }
    }
}
