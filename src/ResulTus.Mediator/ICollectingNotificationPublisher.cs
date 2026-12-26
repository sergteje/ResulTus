// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Mediator;

/// <summary>Opt-in sequential notification publication that collects handler failures.</summary>
public interface ICollectingNotificationPublisher
{
    /// <summary>
    /// Invokes every eligible generated handler in its deterministic order. Ordinary handler
    /// exceptions are aggregated after dispatch; cancellation stops dispatch instead.
    /// </summary>
    /// <typeparam name="TNotification">The notification type.</typeparam>
    /// <param name="notification">The notification to publish.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>A task that completes after all eligible handlers have run.</returns>
    /// <exception cref="AggregateException">One or more handlers failed. The inner exceptions retain handler order.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled or a handler signalled cancellation.</exception>
    ValueTask PublishCollecting<TNotification>(
        TNotification notification,
        CancellationToken cancellationToken = default)
        where TNotification : INotification;
}
