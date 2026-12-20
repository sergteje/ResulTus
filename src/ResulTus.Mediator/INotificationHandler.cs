// Copyright (c) ResulTus. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Mediator;

/// <summary>
/// Handles one notification type. Several handlers may handle the same notification.
/// </summary>
/// <typeparam name="TNotification">The notification type handled.</typeparam>
public interface INotificationHandler<TNotification>
    where TNotification : INotification
{
    /// <summary>
    /// Handles <paramref name="notification"/>.
    /// </summary>
    /// <param name="notification">The notification to handle.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>A task that completes when the handler finishes.</returns>
    ValueTask Handle(TNotification notification, CancellationToken cancellationToken);
}
