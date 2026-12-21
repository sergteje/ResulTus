// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;

namespace ResulTus.Union;

/// <summary>
/// Optional conversions between <see cref="Option{T}"/>, <see cref="Either{TLeft, TRight}"/> and
/// <see cref="Result{T}"/> / <see cref="Error"/>. The cross-cutting ResulTus modules keep operating
/// on <see cref="Result{T}"/>; convert at the boundary.
/// </summary>
public static class UnionResultExtensions
{
    /// <summary>Converts <paramref name="option"/> to a <see cref="Result{T}"/>.</summary>
    /// <typeparam name="T">The payload type.</typeparam>
    /// <param name="option">The option to convert.</param>
    /// <param name="error">The error used when the option is <c>None</c>.</param>
    /// <returns>The payload as success, or <paramref name="error"/> as failure.</returns>
    public static Result<T> ToResult<T>(this Option<T> option, Error error)
        => option.TryGetValue(out var value) ? Result<T>.Success(value) : Result<T>.Failure(error);

    /// <summary>Converts <paramref name="option"/> to a <see cref="Result{T}"/> using a lazy error.</summary>
    /// <typeparam name="T">The payload type.</typeparam>
    /// <param name="option">The option to convert.</param>
    /// <param name="errorFactory">Builds the error only when <c>None</c>.</param>
    /// <returns>The payload as success, or the produced error as failure.</returns>
    public static Result<T> ToResult<T>(this Option<T> option, Func<Error> errorFactory)
    {
        ArgumentNullException.ThrowIfNull(errorFactory);
        return option.TryGetValue(out var value) ? Result<T>.Success(value) : Result<T>.Failure(errorFactory());
    }

    /// <summary>Converts a successful <paramref name="result"/> to <c>Some</c>; a failure becomes <c>None</c>.</summary>
    /// <typeparam name="T">The payload type.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <returns>The option view of the result.</returns>
    public static Option<T> ToOption<T>(this Result<T> result)
        => result.TryGetValue(out var value) ? Option<T>.Some(value!) : Option<T>.None;

    /// <summary>Converts an either to a <see cref="Result{T}"/>.</summary>
    /// <typeparam name="TLeft">The left error type.</typeparam>
    /// <typeparam name="TRight">The success payload type.</typeparam>
    /// <param name="either">The either to convert.</param>
    /// <param name="mapError">Maps the left value to an <see cref="Error"/>.</param>
    /// <returns>The right as success, or the mapped left as failure.</returns>
    public static Result<TRight> ToResult<TLeft, TRight>(this Either<TLeft, TRight> either, Func<TLeft, Error> mapError)
    {
        ArgumentNullException.ThrowIfNull(mapError);
        return either.TryGetRight(out var right)
            ? Result<TRight>.Success(right)
            : Result<TRight>.Failure(mapError(GetLeft(either)));
    }

    private static TLeft GetLeft<TLeft, TRight>(Either<TLeft, TRight> either)
    {
        either.TryGetLeft(out var left);
        return left!;
    }

    /// <summary>Converts a result to an either using <paramref name="mapError"/> for the failure side.</summary>
    /// <typeparam name="TLeft">The left error type.</typeparam>
    /// <typeparam name="TRight">The success payload type.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="mapError">Maps the error to the left value.</param>
    /// <returns>The success as right, or the mapped error as left.</returns>
    public static Either<TLeft, TRight> ToEither<TLeft, TRight>(this Result<TRight> result, Func<Error, TLeft> mapError)
    {
        ArgumentNullException.ThrowIfNull(mapError);
        return result.TryGetValue(out var value)
            ? Either<TLeft, TRight>.Right(value!)
            : Either<TLeft, TRight>.Left(mapError(GetError(result)));
    }

    private static Error GetError<T>(Result<T> result)
    {
        result.TryGetError(out var error);
        return error;
    }
}
