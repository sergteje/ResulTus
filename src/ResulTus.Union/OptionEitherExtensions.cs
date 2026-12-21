// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Union;

/// <summary>
/// Conversions between <see cref="Option{T}"/> and <see cref="Either{TLeft, TRight}"/>. A
/// <c>Right</c> becomes <c>Some</c> and a <c>Left</c> becomes <c>None</c>; moving back supplies the
/// left value used when the option is <c>None</c>.
/// </summary>
public static class OptionEitherExtensions
{
    /// <summary>Converts a right either to <c>Some</c> and a left either to <c>None</c>.</summary>
    /// <typeparam name="TLeft">The left alternative type.</typeparam>
    /// <typeparam name="TRight">The right alternative type.</typeparam>
    /// <param name="either">The either to convert.</param>
    /// <returns><c>Some</c> with the right value, or <c>None</c> for a left either.</returns>
    public static Option<TRight> ToOption<TLeft, TRight>(this Either<TLeft, TRight> either)
        => either.TryGetRight(out var right) ? Option<TRight>.Some(right) : Option<TRight>.None;

    /// <summary>Converts <c>Some</c> to a right either and <c>None</c> to a left either.</summary>
    /// <typeparam name="TLeft">The left alternative type.</typeparam>
    /// <typeparam name="T">The payload type.</typeparam>
    /// <param name="option">The option to convert.</param>
    /// <param name="leftWhenNone">The left value used when the option is <c>None</c>.</param>
    /// <returns><c>Right</c> with the payload, or <c>Left</c> with <paramref name="leftWhenNone"/>.</returns>
    public static Either<TLeft, T> ToEither<TLeft, T>(this Option<T> option, TLeft leftWhenNone)
        => option.TryGetValue(out var value)
            ? Either<TLeft, T>.Right(value!)
            : Either<TLeft, T>.Left(leftWhenNone);

    /// <summary>Converts <c>Some</c> to a right either and <c>None</c> to a lazily built left either.</summary>
    /// <typeparam name="TLeft">The left alternative type.</typeparam>
    /// <typeparam name="T">The payload type.</typeparam>
    /// <param name="option">The option to convert.</param>
    /// <param name="leftFactory">Builds the left value only when the option is <c>None</c>.</param>
    /// <returns><c>Right</c> with the payload, or <c>Left</c> with the produced value.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="leftFactory"/> is <c>null</c>.</exception>
    public static Either<TLeft, T> ToEither<TLeft, T>(this Option<T> option, Func<TLeft> leftFactory)
    {
        ArgumentNullException.ThrowIfNull(leftFactory);
        return option.TryGetValue(out var value)
            ? Either<TLeft, T>.Right(value!)
            : Either<TLeft, T>.Left(leftFactory());
    }
}
