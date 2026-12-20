// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Mediator;

/// <summary>
/// Dispatches requests through their source-generated, reflection-free pipeline.
/// </summary>
public interface IMediator
{
    /// <summary>
    /// Sends <paramref name="request"/> through its behavior pipeline to its handler.
    /// </summary>
    /// <typeparam name="TResponse">The response type.</typeparam>
    /// <param name="request">The request to dispatch.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The response produced by the pipeline.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <c>null</c>.</exception>
    ValueTask<TResponse> Send<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends <paramref name="request"/> through its behavior pipeline to its handler without
    /// boxing a value-type request.
    /// </summary>
    /// <typeparam name="TRequest">The concrete request type.</typeparam>
    /// <typeparam name="TResponse">The response type.</typeparam>
    /// <param name="request">The request to dispatch.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The response produced by the pipeline.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <c>null</c>.</exception>
    /// <remarks>
    /// Type inference cannot derive <typeparamref name="TResponse"/> from the constraint, so a
    /// value-type request passes both type arguments explicitly:
    /// <c>mediator.Send&lt;CountRequest, Result&lt;int&gt;&gt;(new CountRequest())</c>. A reference
    /// request can use <see cref="Send{TResponse}(IRequest{TResponse}, CancellationToken)"/>.
    /// </remarks>
    ValueTask<TResponse> Send<TRequest, TResponse>(
        TRequest request,
        CancellationToken cancellationToken = default)
        where TRequest : IRequest<TResponse>;

    /// <summary>
    /// Publishes <paramref name="notification"/> to every handler registered for its type, in
    /// deterministic full-type-name order; zero handlers is a no-op.
    /// </summary>
    /// <typeparam name="TNotification">The notification type.</typeparam>
    /// <param name="notification">The notification to publish.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>A task that completes when every handler has finished.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="notification"/> is <c>null</c>.</exception>
    ValueTask Publish<TNotification>(
        TNotification notification,
        CancellationToken cancellationToken = default)
        where TNotification : INotification;
}
