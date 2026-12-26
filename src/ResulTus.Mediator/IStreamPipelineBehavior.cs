// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Generic;
using System.Threading;

namespace ResulTus.Mediator;

/// <summary>Wraps the asynchronous sequence produced by a streaming request.</summary>
/// <typeparam name="TRequest">The streaming request type.</typeparam>
/// <typeparam name="TResponse">The stream element type.</typeparam>
public interface IStreamPipelineBehavior<TRequest, TResponse>
    where TRequest : IStreamRequest<TResponse>
{
    /// <summary>Transforms the next sequence or supplies a sequence without invoking it.</summary>
    /// <param name="request">The streaming request.</param>
    /// <param name="next">The next behavior, or the handler.</param>
    /// <param name="cancellationToken">The effective dispatch and enumeration cancellation token.</param>
    /// <returns>The asynchronous sequence of responses.</returns>
    /// <remarks>
    /// Forward <paramref name="cancellationToken"/> to <paramref name="next"/> and to its enumeration.
    /// Dispose any downstream enumerator you acquire, including when terminating early.
    /// </remarks>
    IAsyncEnumerable<TResponse> Handle(
        TRequest request,
        StreamHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken);
}
