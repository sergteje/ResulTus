// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Generic;
using System.Threading;

namespace ResulTus.Mediator;

/// <summary>Invokes the next step of a generated streaming pipeline.</summary>
/// <typeparam name="TRequest">The streaming request type.</typeparam>
/// <typeparam name="TResponse">The stream element type.</typeparam>
/// <param name="request">The streaming request passed along the chain.</param>
/// <param name="cancellationToken">The token passed along the chain.</param>
/// <returns>The asynchronous sequence of responses.</returns>
public delegate IAsyncEnumerable<TResponse> StreamHandlerDelegate<TRequest, TResponse>(
    TRequest request,
    CancellationToken cancellationToken);
