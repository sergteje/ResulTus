// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics.CodeAnalysis;

namespace ResulTus.Union;

/// <summary>
/// A two-alternative union storing exactly one of <typeparamref name="T1"/> or
/// <typeparamref name="T2"/> without boxing. The default value is a default <c>T1</c>.
/// </summary>
/// <typeparam name="T1">The first alternative type.</typeparam>
/// <typeparam name="T2">The second alternative type.</typeparam>
public readonly record struct Union<T1, T2>
{
    private readonly T1 _first;
    private readonly T2 _second;
    private readonly bool _isSecond;

    private Union(bool isSecond, T1 first, T2 second)
    {
        _isSecond = isSecond;
        _first = first;
        _second = second;
    }

    /// <summary>Creates a union holding the first alternative.</summary>
    /// <param name="value">The first value.</param>
    /// <returns>A union holding <paramref name="value"/>.</returns>
    public static Union<T1, T2> First(T1 value) => new(false, value, default!);

    /// <summary>Creates a union holding the second alternative.</summary>
    /// <param name="value">The second value.</param>
    /// <returns>A union holding <paramref name="value"/>.</returns>
    public static Union<T1, T2> Second(T2 value) => new(true, default!, value);

    /// <summary>Gets a value indicating whether the first alternative is active.</summary>
    public bool IsFirst => !_isSecond;

    /// <summary>Gets a value indicating whether the second alternative is active.</summary>
    public bool IsSecond => _isSecond;

    /// <summary>Matches the active alternative.</summary>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="onFirst">Invoked with the first value.</param>
    /// <param name="onSecond">Invoked with the second value.</param>
    /// <returns>The result of the invoked branch.</returns>
    /// <exception cref="ArgumentNullException">Either callback is <c>null</c>.</exception>
    public TResult Match<TResult>(Func<T1, TResult> onFirst, Func<T2, TResult> onSecond)
    {
        ArgumentNullException.ThrowIfNull(onFirst);
        ArgumentNullException.ThrowIfNull(onSecond);
        return _isSecond ? onSecond(_second) : onFirst(_first);
    }

    /// <summary>Attempts to read the first value.</summary>
    /// <param name="value">The first value when <c>IsFirst</c>.</param>
    /// <returns><c>true</c> when <c>IsFirst</c>; otherwise <c>false</c>.</returns>
    public bool TryGetFirst([MaybeNullWhen(false)] out T1 value)
    {
        value = _first;
        return !_isSecond;
    }

    /// <summary>Attempts to read the second value.</summary>
    /// <param name="value">The second value when <c>IsSecond</c>.</param>
    /// <returns><c>true</c> when <c>IsSecond</c>; otherwise <c>false</c>.</returns>
    public bool TryGetSecond([MaybeNullWhen(false)] out T2 value)
    {
        value = _second;
        return _isSecond;
    }

    /// <summary>Maps the first alternative; the second stays untouched.</summary>
    /// <typeparam name="TNewFirst">The mapped first type.</typeparam>
    /// <param name="map">The mapping function.</param>
    /// <returns>The mapped union.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is <c>null</c>.</exception>
    public Union<TNewFirst, T2> MapFirst<TNewFirst>(Func<T1, TNewFirst> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return _isSecond
            ? Union<TNewFirst, T2>.Second(_second)
            : Union<TNewFirst, T2>.First(map(_first));
    }

    /// <summary>Maps the second alternative; the first stays untouched.</summary>
    /// <typeparam name="TNewSecond">The mapped second type.</typeparam>
    /// <param name="map">The mapping function.</param>
    /// <returns>The mapped union.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is <c>null</c>.</exception>
    public Union<T1, TNewSecond> MapSecond<TNewSecond>(Func<T2, TNewSecond> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return _isSecond
            ? Union<T1, TNewSecond>.Second(map(_second))
            : Union<T1, TNewSecond>.First(_first);
    }

    /// <summary>Maps the active alternative without changing its side.</summary>
    /// <typeparam name="TNewFirst">The mapped first type.</typeparam>
    /// <typeparam name="TNewSecond">The mapped second type.</typeparam>
    /// <param name="mapFirst">The first mapping function.</param>
    /// <param name="mapSecond">The second mapping function.</param>
    /// <returns>The mapped union.</returns>
    /// <exception cref="ArgumentNullException">Either callback is <c>null</c>.</exception>
    public Union<TNewFirst, TNewSecond> BiMap<TNewFirst, TNewSecond>(
        Func<T1, TNewFirst> mapFirst, Func<T2, TNewSecond> mapSecond)
    {
        ArgumentNullException.ThrowIfNull(mapFirst);
        ArgumentNullException.ThrowIfNull(mapSecond);
        return _isSecond
            ? Union<TNewFirst, TNewSecond>.Second(mapSecond(_second))
            : Union<TNewFirst, TNewSecond>.First(mapFirst(_first));
    }
}
