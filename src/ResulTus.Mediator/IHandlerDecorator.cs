// Copyright (c) ResulTus. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Mediator;

/// <summary>
/// Wraps one handler call. A decorator is opted in with <see cref="HandlerDecoratorAttribute"/>,
/// resolved from DI and registered with the mediator like a handler.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IHandlerDecorator<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <summary>Wraps <paramref name="next"/> for <paramref name="request"/>.</summary>
    /// <param name="request">The request being handled.</param>
    /// <param name="next">The inner handler call.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The response produced by the decorator or the inner call.</returns>
    ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken);
}
