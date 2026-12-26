// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics.CodeAnalysis;

namespace ResulTus.Union;

/// <summary>
/// A value that is either <c>Some</c> with a payload or <c>None</c>. The default value is
/// <c>None</c>.
/// </summary>
/// <typeparam name="T">The payload type.</typeparam>
public readonly record struct Option<T>
{
    private readonly T _value;
    private readonly bool _isSome;

    private Option(T value)
    {
        _value = value;
        _isSome = true;
    }

    /// <summary>Creates an option carrying <paramref name="value"/>.</summary>
    /// <param name="value">The payload.</param>
    /// <returns>A <c>Some</c> option.</returns>
    public static Option<T> Some(T value) => new(value);

    /// <summary>Gets the <c>None</c> option.</summary>
    public static Option<T> None => default;

    /// <summary>Gets a value indicating whether the option carries a value.</summary>
    public bool IsSome => _isSome;

    /// <summary>Gets a value indicating whether the option is <c>None</c>.</summary>
    public bool IsNone => !_isSome;

    /// <summary>Matches the option state.</summary>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="onSome">Invoked with the payload when <c>Some</c>.</param>
    /// <param name="onNone">Invoked when <c>None</c>.</param>
    /// <returns>The result of the invoked branch.</returns>
    /// <exception cref="ArgumentNullException">Either callback is <c>null</c>.</exception>
    public TResult Match<TResult>(Func<T, TResult> onSome, Func<TResult> onNone)
    {
        ArgumentNullException.ThrowIfNull(onSome);
        ArgumentNullException.ThrowIfNull(onNone);
        return _isSome ? onSome(_value) : onNone();
    }

    /// <summary>Attempts to read the payload.</summary>
    /// <param name="value">The payload when <c>Some</c>; otherwise the default of <typeparamref name="T"/>.</param>
    /// <returns><c>true</c> when <c>Some</c>; otherwise <c>false</c>.</returns>
    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        value = _value;
        return _isSome;
    }

    /// <summary>Gets the payload or the default of <typeparamref name="T"/>.</summary>
    /// <returns>The payload when <c>Some</c>; otherwise <c>default</c>.</returns>
    [return: MaybeNull]
    public T GetValueOrDefault() => _isSome ? _value : default;

    /// <summary>Gets the payload or <paramref name="fallback"/>.</summary>
    /// <param name="fallback">The value returned when <c>None</c>.</param>
    /// <returns>The payload when <c>Some</c>; otherwise <paramref name="fallback"/>.</returns>
    public T GetValueOr(T fallback) => _isSome ? _value : fallback;

    /// <summary>Transforms the payload when <c>Some</c>; <c>None</c> stays <c>None</c>.</summary>
    /// <typeparam name="TResult">The mapped payload type.</typeparam>
    /// <param name="map">The mapping function.</param>
    /// <returns>A mapped option.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is <c>null</c>.</exception>
    public Option<TResult> Map<TResult>(Func<T, TResult> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return _isSome ? Option<TResult>.Some(map(_value)) : Option<TResult>.None;
    }

    /// <summary>Binds the payload when <c>Some</c>; <c>None</c> stays <c>None</c>.</summary>
    /// <typeparam name="TResult">The bound payload type.</typeparam>
    /// <param name="bind">The binding function.</param>
    /// <returns>The bound option.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="bind"/> is <c>null</c>.</exception>
    public Option<TResult> Bind<TResult>(Func<T, Option<TResult>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);
        return _isSome ? bind(_value) : Option<TResult>.None;
    }

    /// <summary>Keeps the option when <paramref name="predicate"/> accepts the payload; otherwise returns <c>None</c>.</summary>
    /// <param name="predicate">The predicate tested on <c>Some</c>.</param>
    /// <returns><c>Some</c> when the predicate accepts it; otherwise <c>None</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> is <c>null</c>.</exception>
    public Option<T> Filter(Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return _isSome && predicate(_value) ? this : None;
    }

    /// <summary>Gets the payload or lazily produces a fallback when <c>None</c>.</summary>
    /// <param name="fallback">The fallback function, invoked only when <c>None</c>.</param>
    /// <returns>The payload or the produced fallback.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="fallback"/> is <c>null</c>.</exception>
    public T GetValueOrElse(Func<T> fallback)
    {
        ArgumentNullException.ThrowIfNull(fallback);
        return _isSome ? _value : fallback();
    }

    /// <summary>Keeps <c>Some</c> or lazily produces an alternative option when <c>None</c>.</summary>
    /// <param name="alternative">The alternative function, invoked only when <c>None</c>.</param>
    /// <returns>This option or the produced alternative.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="alternative"/> is <c>null</c>.</exception>
    public Option<T> OrElse(Func<Option<T>> alternative)
    {
        ArgumentNullException.ThrowIfNull(alternative);
        return _isSome ? this : alternative();
    }

    /// <summary>Pairs the payloads only when both options are <c>Some</c>.</summary>
    /// <typeparam name="TOther">The other payload type.</typeparam>
    /// <param name="other">The other option.</param>
    /// <returns>A pair of payloads or <c>None</c>.</returns>
    public Option<(T, TOther)> Zip<TOther>(Option<TOther> other)
        => _isSome && other.TryGetValue(out var value)
            ? Option<(T, TOther)>.Some((_value, value))
            : Option<(T, TOther)>.None;

    /// <summary>Combines the payloads only when both options are <c>Some</c>.</summary>
    /// <typeparam name="TOther">The other payload type.</typeparam>
    /// <typeparam name="TResult">The combined payload type.</typeparam>
    /// <param name="other">The other option.</param>
    /// <param name="selector">The combining function.</param>
    /// <returns>The combined payload or <c>None</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="selector"/> is <c>null</c>.</exception>
    public Option<TResult> Zip<TOther, TResult>(Option<TOther> other, Func<T, TOther, TResult> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return _isSome && other.TryGetValue(out var value)
            ? Option<TResult>.Some(selector(_value, value))
            : Option<TResult>.None;
    }
}
