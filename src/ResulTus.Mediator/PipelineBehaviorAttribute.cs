// Copyright (c) ResulTus. All rights reserved.

using System;

namespace ResulTus.Mediator;

/// <summary>
/// Declares the position of a pipeline behavior. Lower orders run outermost, so they see the
/// request first and the response last.
/// </summary>
/// <remarks>
/// The generated pipeline closes every behavior per request at compile time, so the order cannot
/// be changed at runtime; without the attribute a behavior has order <c>0</c> and ties break by
/// full type name.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class PipelineBehaviorAttribute : Attribute
{
    /// <summary>
    /// Initializes a new <see cref="PipelineBehaviorAttribute"/>.
    /// </summary>
    /// <param name="order">The behavior's position; lower runs outermost.</param>
    public PipelineBehaviorAttribute(int order)
    {
        Order = order;
    }

    /// <summary>
    /// Gets the behavior's position; lower runs outermost.
    /// </summary>
    public int Order { get; }
}
