// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper;

/// <summary>
/// Assigns a target property or field only when a boolean source member is true; otherwise the
/// target member keeps its default value for creation or its existing value for updates.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class MapConditionAttribute : Attribute
{
    /// <summary>
    /// Initializes the attribute with the target property and the condition property names.
    /// </summary>
    /// <param name="target">The target writable member name; must not be blank.</param>
    /// <param name="condition">The boolean source member name; must not be blank.</param>
    /// <exception cref="ArgumentException"><paramref name="target"/> or <paramref name="condition"/> is null or whitespace.</exception>
    public MapConditionAttribute(string target, string condition)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            throw new ArgumentException("The target member name is required.", nameof(target));
        }

        if (string.IsNullOrWhiteSpace(condition))
        {
            throw new ArgumentException("The condition member name is required.", nameof(condition));
        }

        Target = target;
        Condition = condition;
    }

    /// <summary>Gets the target writable member name.</summary>
    public string Target { get; }

    /// <summary>Gets the boolean source property name.</summary>
    public string Condition { get; }
}
