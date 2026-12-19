// Copyright (c) ResulTus. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Mediator;

/// <summary>
/// Wraps the handling pipeline of a request, for example to short-circuit, log or validate it.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <summary>
    /// Handles <paramref name="request"/> or calls <paramref name="next"/> to continue the pipeline.
    /// </summary>
    /// <param name="request">The request being dispatched.</param>
    /// <param name="next">The next step: another behavior, or the handler itself.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The response produced by this behavior or by the rest of the pipeline.</returns>
    ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken);
}
