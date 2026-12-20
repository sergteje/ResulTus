// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Generic;
using System.Threading;

namespace ResulTus.Mediator;

/// <summary>Creates asynchronous response streams for streaming requests.</summary>
public interface IStreamMediator
{
    /// <summary>Creates the asynchronous response stream for <paramref name="request"/>.</summary>
    /// <typeparam name="TResponse">The element type produced by the stream.</typeparam>
    /// <param name="request">The streaming request to handle.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The asynchronous sequence of responses.</returns>
    IAsyncEnumerable<TResponse> CreateStream<TResponse>(
        IStreamRequest<TResponse> request,
        CancellationToken cancellationToken = default);
}
