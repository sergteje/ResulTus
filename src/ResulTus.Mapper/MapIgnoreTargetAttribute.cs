// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper;

/// <summary>
/// Skips a writable target property or field on a mapping method without requiring a source member.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class MapIgnoreTargetAttribute : Attribute
{
    /// <summary>
    /// Initializes the attribute with the target member name.
    /// </summary>
    /// <param name="member">The target member name; must not be blank.</param>
    /// <exception cref="ArgumentException"><paramref name="member"/> is null or whitespace.</exception>
    public MapIgnoreTargetAttribute(string member)
    {
        if (string.IsNullOrWhiteSpace(member))
        {
            throw new ArgumentException("The target member name is required.", nameof(member));
        }

        Member = member;
    }

    /// <summary>Gets the target property name.</summary>
    public string Member { get; }
}
