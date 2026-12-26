// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics.CodeAnalysis;

namespace ResulTus.Union;

/// <summary>
/// A value that is either a <c>Left</c> or a <c>Right</c>. The default value is a default
/// <c>Left</c>.
/// </summary>
/// <typeparam name="TLeft">The left alternative type.</typeparam>
/// <typeparam name="TRight">The right alternative type.</typeparam>
public readonly record struct Either<TLeft, TRight>
{
    private readonly TLeft _left;
    private readonly TRight _right;
    private readonly bool _isRight;

    private Either(bool isRight, TLeft left, TRight right)
    {
        _isRight = isRight;
        _left = left;
        _right = right;
    }

    /// <summary>Creates a <c>Left</c> value.</summary>
    /// <param name="value">The left value.</param>
    /// <returns>A left either.</returns>
    public static Either<TLeft, TRight> Left(TLeft value) => new(false, value, default!);

    /// <summary>Creates a <c>Right</c> value.</summary>
    /// <param name="value">The right value.</param>
    /// <returns>A right either.</returns>
    public static Either<TLeft, TRight> Right(TRight value) => new(true, default!, value);

    /// <summary>Gets a value indicating whether this is a <c>Left</c>.</summary>
    public bool IsLeft => !_isRight;

    /// <summary>Gets a value indicating whether this is a <c>Right</c>.</summary>
    public bool IsRight => _isRight;

    /// <summary>Matches the either side.</summary>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="onLeft">Invoked with the left value.</param>
    /// <param name="onRight">Invoked with the right value.</param>
    /// <returns>The result of the invoked branch.</returns>
    /// <exception cref="ArgumentNullException">Either callback is <c>null</c>.</exception>
    public TResult Match<TResult>(Func<TLeft, TResult> onLeft, Func<TRight, TResult> onRight)
    {
        ArgumentNullException.ThrowIfNull(onLeft);
        ArgumentNullException.ThrowIfNull(onRight);
        return _isRight ? onRight(_right) : onLeft(_left);
    }

    /// <summary>Attempts to read the left value.</summary>
    /// <param name="value">The left value when <c>IsLeft</c>.</param>
    /// <returns><c>true</c> when <c>IsLeft</c>; otherwise <c>false</c>.</returns>
    public bool TryGetLeft([MaybeNullWhen(false)] out TLeft value)
    {
        value = _left;
        return !_isRight;
    }

    /// <summary>Attempts to read the right value.</summary>
    /// <param name="value">The right value when <c>IsRight</c>.</param>
    /// <returns><c>true</c> when <c>IsRight</c>; otherwise <c>false</c>.</returns>
    public bool TryGetRight([MaybeNullWhen(false)] out TRight value)
    {
        value = _right;
        return _isRight;
    }

    /// <summary>Maps the right value; left stays untouched.</summary>
    /// <typeparam name="TNewRight">The mapped right type.</typeparam>
    /// <param name="map">The mapping function.</param>
    /// <returns>The mapped either.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is <c>null</c>.</exception>
    public Either<TLeft, TNewRight> Map<TNewRight>(Func<TRight, TNewRight> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return _isRight
            ? Either<TLeft, TNewRight>.Right(map(_right))
            : Either<TLeft, TNewRight>.Left(_left);
    }

    /// <summary>Maps the left value; right stays untouched.</summary>
    /// <typeparam name="TNewLeft">The mapped left type.</typeparam>
    /// <param name="map">The mapping function.</param>
    /// <returns>The mapped either.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is <c>null</c>.</exception>
    public Either<TNewLeft, TRight> MapLeft<TNewLeft>(Func<TLeft, TNewLeft> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return _isRight
            ? Either<TNewLeft, TRight>.Right(_right)
            : Either<TNewLeft, TRight>.Left(map(_left));
    }

    /// <summary>Binds the right value; left stays untouched.</summary>
    /// <typeparam name="TNewRight">The bound right type.</typeparam>
    /// <param name="bind">The binding function.</param>
    /// <returns>The bound either.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="bind"/> is <c>null</c>.</exception>
    public Either<TLeft, TNewRight> Bind<TNewRight>(Func<TRight, Either<TLeft, TNewRight>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);
        return _isRight ? bind(_right) : Either<TLeft, TNewRight>.Left(_left);
    }

    /// <summary>Maps the active alternative without changing its side.</summary>
    /// <typeparam name="TNewLeft">The mapped left type.</typeparam>
    /// <typeparam name="TNewRight">The mapped right type.</typeparam>
    /// <param name="mapLeft">The left mapping function.</param>
    /// <param name="mapRight">The right mapping function.</param>
    /// <returns>The mapped either.</returns>
    /// <exception cref="ArgumentNullException">Either callback is <c>null</c>.</exception>
    public Either<TNewLeft, TNewRight> BiMap<TNewLeft, TNewRight>(
        Func<TLeft, TNewLeft> mapLeft, Func<TRight, TNewRight> mapRight)
    {
        ArgumentNullException.ThrowIfNull(mapLeft);
        ArgumentNullException.ThrowIfNull(mapRight);
        return _isRight
            ? Either<TNewLeft, TNewRight>.Right(mapRight(_right))
            : Either<TNewLeft, TNewRight>.Left(mapLeft(_left));
    }
}
