// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Runtime.CompilerServices;

namespace ResulTus.Extensions;

/// <summary>
/// Synchronous pipeline extensions for <see cref="Result{T}"/>.
/// </summary>
/// <remarks>
/// Every method short-circuits on failure: a failed result travels through the pipeline
/// untouched until something recovers it. No method allocates on the heap on either path —
/// the only allocation is the delegate the caller supplies.
/// </remarks>
public static class ResultExtensions
{
    /// <summary>Explicitly requires a non-null reference value from a nullable success result.</summary>
    /// <typeparam name="T">The reference type of the success value.</typeparam>
    /// <param name="result">The nullable value result.</param>
    /// <param name="errorFactory">Creates the error only for a successful null value.</param>
    /// <returns>A non-null success, the existing failure, or the failure produced by the error factory.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorFactory"/> is null.</exception>
    public static Result<T> RequireValue<T>(this Result<T?> result, Func<Error> errorFactory)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(errorFactory);

        if (!result.TryGetValue(out var value, out var error))
        {
            return Result<T>.Failure(error);
        }

        return value is null ? Result<T>.Failure(errorFactory()) : Result<T>.Success(value);
    }

    /// <summary>
    /// Projects the success value with <paramref name="map"/>, leaving a failure untouched.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <typeparam name="TOut">The type produced by <paramref name="map"/>.</typeparam>
    /// <param name="result">The result to map.</param>
    /// <param name="map">Function applied to the success value. Never invoked on failure.</param>
    /// <returns>A success holding the mapped value, or the original failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<TOut> Map<T, TOut>(this Result<T> result, Func<T, TOut> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return result.TryGetValue(out var value, out var error)
            ? Result<TOut>.Success(map(value!))
            : Result<TOut>.Failure(error);
    }

    /// <summary>
    /// Chains another result-producing operation on the success value, leaving a failure untouched.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <typeparam name="TOut">The type of the chained success value.</typeparam>
    /// <param name="result">The result to bind.</param>
    /// <param name="bind">Function producing the next result. Never invoked on failure.</param>
    /// <returns>The result produced by <paramref name="bind"/>, or the original failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="bind"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<TOut> Bind<T, TOut>(this Result<T> result, Func<T, Result<TOut>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return result.TryGetValue(out var value, out var error)
            ? bind(value!)
            : Result<TOut>.Failure(error);
    }

    /// <summary>
    /// Chains a unit result on the success value, leaving a failure untouched.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to bind.</param>
    /// <param name="bind">Function producing the next unit result. Never invoked on failure.</param>
    /// <returns>The unit result produced by <paramref name="bind"/>, or the original failure.</returns>
    /// <remarks>
    /// The value-bearing overload returns <see cref="Result{TOut}"/>, so a caller that only needs the
    /// outcome does not have to wrap it in a dummy success value.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="bind"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result Bind<T>(this Result<T> result, Func<T, Result> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return result.TryGetValue(out var value, out var error)
            ? bind(value!)
            : Result.Failure(error);
    }

    /// <summary>
    /// Combines two results into one holding both success values in argument order, or returns the
    /// first failure.
    /// </summary>
    /// <typeparam name="TFirst">The type of the first success value.</typeparam>
    /// <typeparam name="TSecond">The type of the second success value.</typeparam>
    /// <param name="first">The first result.</param>
    /// <param name="second">The second result.</param>
    /// <returns>A success holding both values, or the first error in argument order.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<(TFirst First, TSecond Second)> Combine<TFirst, TSecond>(
        this Result<TFirst> first,
        Result<TSecond> second)
    {
        if (!first.TryGetValue(out var firstValue, out var firstError))
        {
            return Result<(TFirst First, TSecond Second)>.Failure(firstError);
        }

        return second.TryGetValue(out var secondValue, out var secondError)
            ? Result<(TFirst First, TSecond Second)>.Success((firstValue!, secondValue!))
            : Result<(TFirst First, TSecond Second)>.Failure(secondError);
    }

    /// <summary>
    /// Projects the success value using C# query syntax. Alias of <see cref="Map{T, TOut}(Result{T}, Func{T, TOut})"/>.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <typeparam name="TOut">The projected value type.</typeparam>
    /// <param name="result">The result to project.</param>
    /// <param name="map">Projection invoked only on success.</param>
    /// <returns>The projected success or the original failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<TOut> Select<T, TOut>(this Result<T> result, Func<T, TOut> map)
        => result.Map(map);

    /// <summary>
    /// Chains a dependent result and projects both successful values, as used by multiple
    /// <c>from</c> clauses in C# query syntax.
    /// </summary>
    /// <typeparam name="TFirst">The first success value type.</typeparam>
    /// <typeparam name="TSecond">The dependent success value type.</typeparam>
    /// <typeparam name="TOut">The projected value type.</typeparam>
    /// <param name="first">The initial result.</param>
    /// <param name="bind">Produces the dependent result, only if <paramref name="first"/> succeeds.</param>
    /// <param name="selector">Projects both values, only if both results succeed.</param>
    /// <returns>The projected success or the first failure in execution order.</returns>
    /// <exception cref="ArgumentNullException">Either delegate is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<TOut> SelectMany<TFirst, TSecond, TOut>(
        this Result<TFirst> first,
        Func<TFirst, Result<TSecond>> bind,
        Func<TFirst, TSecond, TOut> selector)
    {
        ArgumentNullException.ThrowIfNull(bind);
        ArgumentNullException.ThrowIfNull(selector);

        if (!first.TryGetValue(out var firstValue, out var firstError))
        {
            return Result<TOut>.Failure(firstError);
        }

        return bind(firstValue!).TryGetValue(out var secondValue, out var secondError)
            ? Result<TOut>.Success(selector(firstValue!, secondValue!))
            : Result<TOut>.Failure(secondError);
    }

    /// <summary>
    /// Transforms the error of a failed result, leaving a success untouched.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result whose error is mapped.</param>
    /// <param name="map">Function applied to the error. Never invoked on success.</param>
    /// <returns>The original success, or a failure carrying the mapped error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> MapError<T>(this Result<T> result, Func<Error, Error> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return result.TryGetValue(out var value, out var error)
            ? Result<T>.Success(value!)
            : Result<T>.Failure(map(error));
    }

    /// <summary>
    /// Runs a side effect with the success value and returns the original result.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to observe.</param>
    /// <param name="tap">Side effect invoked with the success value. Never invoked on failure.</param>
    /// <returns>The original <paramref name="result"/>, unchanged.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tap"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Tap<T>(this Result<T> result, Action<T> tap)
    {
        ArgumentNullException.ThrowIfNull(tap);

        if (result.TryGetValue(out var value, out _))
        {
            tap(value!);
        }

        return result;
    }

    /// <summary>
    /// Runs a side effect with the success value and returns the original result.
    /// Alias of <see cref="Tap{T}(Result{T}, Action{T})"/>.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to observe.</param>
    /// <param name="onSuccess">Side effect invoked with the success value. Never invoked on failure.</param>
    /// <returns>The original <paramref name="result"/>, unchanged.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="onSuccess"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> OnSuccess<T>(this Result<T> result, Action<T> onSuccess)
        => Tap(result, onSuccess);

    /// <summary>
    /// Runs a side effect with the error of a failed result and returns the original result.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to observe.</param>
    /// <param name="onFailure">Side effect invoked with the error. Never invoked on success.</param>
    /// <returns>The original <paramref name="result"/>, unchanged.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="onFailure"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> OnFailure<T>(this Result<T> result, Action<Error> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onFailure);

        if (result.TryGetValue(out _, out var error))
        {
            return result;
        }

        onFailure(error);
        return result;
    }

    /// <summary>
    /// Invokes exactly one of the two branches depending on the result state.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to switch on.</param>
    /// <param name="onSuccess">Branch invoked with the success value.</param>
    /// <param name="onFailure">Branch invoked with the error.</param>
    /// <exception cref="ArgumentNullException">Any of the branches is <c>null</c>.</exception>
    public static void Switch<T>(this Result<T> result, Action<T> onSuccess, Action<Error> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        if (result.TryGetValue(out var value, out var error))
        {
            onSuccess(value!);
        }
        else
        {
            onFailure(error);
        }
    }

    /// <summary>
    /// Keeps a success only while <paramref name="predicate"/> holds, turning it into a failure
    /// carrying <paramref name="error"/> otherwise. A failure is left untouched.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to guard.</param>
    /// <param name="predicate">Condition the success value must satisfy. Never invoked on failure.</param>
    /// <param name="error">Error used when <paramref name="predicate"/> returns <c>false</c>.</param>
    /// <returns>The original success, a failure carrying <paramref name="error"/>, or the original failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Ensure<T>(this Result<T> result, Func<T, bool> predicate, Error error)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        if (!result.TryGetValue(out var value, out _))
        {
            return result;
        }

        return predicate(value!) ? result : Result<T>.Failure(error);
    }

    /// <summary>
    /// Keeps a success only while <paramref name="predicate"/> holds, building the error from a factory
    /// only when it does not. A failure is left untouched.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to guard.</param>
    /// <param name="predicate">Condition the success value must satisfy. Never invoked on failure.</param>
    /// <param name="errorFactory">
    /// Factory producing the error. Invoked at most once, and only when a successful result fails
    /// <paramref name="predicate"/>.
    /// </param>
    /// <returns>The original success, a failure carrying the produced error, or the original failure.</returns>
    /// <remarks>
    /// Overloaded with <see cref="Ensure{T}(Result{T}, Func{T, bool}, Error)"/> and
    /// <see cref="Ensure{T}(Result{T}, Func{T, bool}, Func{T, Error})"/>. A zero-parameter lambda binds
    /// here, a value-aware one binds the other factory overload, and an <see cref="Error"/> value binds
    /// the eager overload. A bare <c>default</c> literal is the exception: it converts to both
    /// <see cref="Error"/> and <c>Func&lt;Error&gt;</c> and is ambiguous, so write <c>default(Error)</c>
    /// when the eager overload is the one you mean.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> or <paramref name="errorFactory"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Ensure<T>(this Result<T> result, Func<T, bool> predicate, Func<Error> errorFactory)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(errorFactory);

        if (!result.TryGetValue(out var value, out _))
        {
            return result;
        }

        return predicate(value!) ? result : Result<T>.Failure(errorFactory());
    }

    /// <summary>
    /// Keeps a success only while <paramref name="predicate"/> holds, building the error from the success
    /// value only when it does not. A failure is left untouched.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to guard.</param>
    /// <param name="predicate">Condition the success value must satisfy. Never invoked on failure.</param>
    /// <param name="errorFactory">
    /// Factory producing the error from the success value. Invoked at most once, and only when a
    /// successful result fails <paramref name="predicate"/>.
    /// </param>
    /// <returns>The original success, a failure carrying the produced error, or the original failure.</returns>
    /// <remarks>
    /// Use this overload when the message must mention the rejected value; it is the only form that
    /// receives the value after the predicate has already judged it.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> or <paramref name="errorFactory"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Ensure<T>(this Result<T> result, Func<T, bool> predicate, Func<T, Error> errorFactory)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(errorFactory);

        if (!result.TryGetValue(out var value, out _))
        {
            return result;
        }

        return predicate(value!) ? result : Result<T>.Failure(errorFactory(value!));
    }

    /// <summary>
    /// Recovers a failure with a value produced from its error. A success is left untouched.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to recover.</param>
    /// <param name="recover">Function producing the recovery value. Never invoked on success.</param>
    /// <returns>The original success, or a success holding the recovered value.</returns>
    /// <remarks>
    /// Overloaded with <see cref="Recover{T}(Result{T}, Func{Error, Result{T}})"/>. The two never collide:
    /// a lambda that returns a <typeparamref name="T"/> binds here because the identity conversion beats
    /// the user-defined conversion into <see cref="Result{T}"/>, and a lambda that returns the result
    /// struct binds the other overload.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="recover"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Recover<T>(this Result<T> result, Func<Error, T> recover)
    {
        ArgumentNullException.ThrowIfNull(recover);

        return result.TryGetValue(out var value, out var error)
            ? Result<T>.Success(value!)
            : Result<T>.Success(recover(error));
    }

    /// <summary>
    /// Recovers a failure with another result produced from its error. A success is left untouched.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to recover.</param>
    /// <param name="recover">Function producing the recovery result. Never invoked on success.</param>
    /// <returns>The original success, or the result produced by <paramref name="recover"/>.</returns>
    /// <remarks>
    /// Overloaded with <see cref="Recover{T}(Result{T}, Func{Error, T})"/>. The two never collide: a lambda
    /// that returns the result struct binds here, and one that returns a <typeparamref name="T"/> binds the
    /// other overload by conversion betterness.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="recover"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Recover<T>(this Result<T> result, Func<Error, Result<T>> recover)
    {
        ArgumentNullException.ThrowIfNull(recover);

        return result.TryGetValue(out var value, out var error)
            ? Result<T>.Success(value!)
            : recover(error);
    }

    /// <summary>
    /// Runs a cleanup action with the outcome — the success value and <see cref="Error.None"/>,
    /// or the default value and the error — and returns the original result unchanged.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to finalize.</param>
    /// <param name="finallyAction">Action invoked exactly once, on either path.</param>
    /// <returns>The original <paramref name="result"/>, unchanged.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="finallyAction"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result<T> Finally<T>(this Result<T> result, Action<T, Error> finallyAction)
    {
        ArgumentNullException.ThrowIfNull(finallyAction);

        var isSuccess = result.TryGetValue(out var value, out var error);
        finallyAction(isSuccess ? value! : default!, isSuccess ? Error.None : error);
        return result;
    }
}
