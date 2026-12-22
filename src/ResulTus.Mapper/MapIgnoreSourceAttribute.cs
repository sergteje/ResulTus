// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper;

/// <summary>
/// Excludes a source member from convention matching on a mapping method.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class MapIgnoreSourceAttribute : Attribute
{
    /// <summary>
    /// Initializes the attribute with the source member name.
    /// </summary>
    /// <param name="member">The source member name; must not be blank.</param>
    /// <exception cref="ArgumentException"><paramref name="member"/> is null or whitespace.</exception>
    public MapIgnoreSourceAttribute(string member)
    {
        if (string.IsNullOrWhiteSpace(member))
        {
            throw new ArgumentException("The source member name is required.", nameof(member));
        }

        Member = member;
    }

    /// <summary>Gets the source member name.</summary>
    public string Member { get; }
}
