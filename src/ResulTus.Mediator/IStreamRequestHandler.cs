// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Generic;
using System.Threading;

namespace ResulTus.Mediator;

/// <summary>
/// Handles one streaming request and returns its asynchronous sequence of responses.
/// </summary>
/// <typeparam name="TRequest">The streaming request type.</typeparam>
/// <typeparam name="TResponse">The element type produced by the stream.</typeparam>
public interface IStreamRequestHandler<TRequest, TResponse>
    where TRequest : IStreamRequest<TResponse>
{
    /// <summary>
    /// Streams the responses for <paramref name="request"/>.
    /// </summary>
    /// <param name="request">The streaming request to handle.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The asynchronous sequence of responses.</returns>
    IAsyncEnumerable<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}
