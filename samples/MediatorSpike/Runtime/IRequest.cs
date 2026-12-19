// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator;

/// <summary>
/// Marks a request whose handler produces a <typeparamref name="TResponse"/>.
/// </summary>
/// <typeparam name="TResponse">The response type produced by the handling pipeline.</typeparam>
public interface IRequest<TResponse>
{
}
