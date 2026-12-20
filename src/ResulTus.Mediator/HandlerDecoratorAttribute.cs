// Copyright (c) ResulTus. All rights reserved.

using System;

namespace ResulTus.Mediator;

/// <summary>
/// Marks a handler decorator: it wraps the handler call, running every declared decorator on the
/// request before the handler and on the response after it. Lower orders run outermost; ties break
/// by full type name.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class HandlerDecoratorAttribute : Attribute
{
    /// <summary>Initializes a decorator with order <c>0</c>.</summary>
    public HandlerDecoratorAttribute()
    {
        Order = 0;
    }

    /// <summary>Initializes a decorator with the given order; lower runs outermost.</summary>
    /// <param name="order">The decorator's position.</param>
    public HandlerDecoratorAttribute(int order)
    {
        Order = order;
    }

    /// <summary>Gets the decorator's position; lower runs outermost.</summary>
    public int Order { get; }
}
