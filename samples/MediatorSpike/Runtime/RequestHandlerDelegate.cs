// Copyright (c) ResulTus. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Mediator;

/// <summary>
/// Invokes the next step of the pipeline: the next behavior, or the handler when the behavior is
/// the innermost one.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
/// <param name="request">The request passed along the pipeline.</param>
/// <param name="cancellationToken">The cancellation token passed along the pipeline.</param>
/// <returns>The response produced by the rest of the pipeline.</returns>
/// <remarks>
/// The request and the token are delegate parameters so a generated pipeline can cache every step
/// as a static field; a parameterless delegate would have to capture them in a closure on every
/// call.
/// </remarks>
public delegate ValueTask<TResponse> RequestHandlerDelegate<TRequest, TResponse>(
    TRequest request,
    CancellationToken cancellationToken);
