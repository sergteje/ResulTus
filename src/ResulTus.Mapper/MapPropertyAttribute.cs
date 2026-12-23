// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper;

/// <summary>
/// Maps a target member from a differently named source member or dotted source property path on a
/// mapping method.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class MapPropertyAttribute : Attribute
{
    /// <summary>
    /// Initializes the attribute with the source and target member names.
    /// </summary>
    /// <param name="source">The source member name or dotted source property path; must not be blank.</param>
    /// <param name="target">The target member or constructor parameter name; must not be blank.</param>
    /// <exception cref="ArgumentException"><paramref name="source"/> or <paramref name="target"/> is null or whitespace.</exception>
    public MapPropertyAttribute(string source, string target)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            throw new ArgumentException("The source member name is required.", nameof(source));
        }

        if (string.IsNullOrWhiteSpace(target))
        {
            throw new ArgumentException("The target member name is required.", nameof(target));
        }

        Source = source;
        Target = target;
    }

    /// <summary>Gets the source member name.</summary>
    public string Source { get; }

    /// <summary>Gets the target member or constructor parameter name.</summary>
    public string Target { get; }
}
