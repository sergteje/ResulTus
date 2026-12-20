// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator;

/// <summary>
/// Marks a request whose handler streams zero or more <typeparamref name="TResponse"/> values.
/// </summary>
/// <typeparam name="TResponse">The element type produced by the stream.</typeparam>
public interface IStreamRequest<TResponse>
{
}
