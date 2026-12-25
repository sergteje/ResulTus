// Copyright (c) ResulTus. All rights reserved.

using System.Collections;
using System.Reflection;

namespace ResulTus.Mediator.Tests;

/// <summary>
/// Notification contract: Publish fans out to every handler in deterministic full-type-name order
/// and zero handlers is a no-op.
/// </summary>
public class MediatorNotificationTests
{
    private const string Source = """
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus.Mediator;

        namespace Sample;

        public sealed record UserCreated(string Name) : INotification;

        public sealed class AlphaHandler : INotificationHandler<UserCreated>
        {
            public ValueTask Handle(UserCreated notification, CancellationToken cancellationToken)
            {
                Hooks.Calls.Add("alpha");
                return default;
            }
        }

        public sealed class BetaHandler : INotificationHandler<UserCreated>
        {
            public ValueTask Handle(UserCreated notification, CancellationToken cancellationToken)
            {
                Hooks.Calls.Add("beta");
                return default;
            }
        }

        public static class Hooks
        {
            public static readonly List<string> Calls = new();
        }

        public sealed record Lonely : INotification;
        """;

    /// <summary>
    /// GIVEN a notification with two handlers
    /// WHEN Publish is awaited
    /// THEN both handlers run in full-type-name order.
    /// </summary>
    [Fact]
    public async Task Publish_ShouldInvokeEveryHandlerInOrder()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly).Mediator;
        var notificationType = assembly.GetType("Sample.UserCreated", throwOnError: true)!;
        var notification = Activator.CreateInstance(notificationType, "ada")!;

        await PublishAsync(mediator, notificationType, notification);

        var calls = (IEnumerable)assembly.GetType("Sample.Hooks", throwOnError: true)!
            .GetField("Calls")!.GetValue(null)!;
        calls.Cast<string>().Should().Equal("alpha", "beta");
    }

    /// <summary>
    /// GIVEN a notification with no handlers
    /// WHEN Publish is awaited
    /// THEN it completes without throwing.
    /// </summary>
    [Fact]
    public async Task Publish_WithNoHandlers_ShouldBeANoOp()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly).Mediator;
        var notificationType = assembly.GetType("Sample.Lonely", throwOnError: true)!;
        var notification = Activator.CreateInstance(notificationType)!;

        var act = async () => await PublishAsync(mediator, notificationType, notification);

        await act.Should().NotThrowAsync();
    }

    /// <summary>A derived notification does not fall through to a subscriber of its base.</summary>
    [Fact]
    public async Task DerivedNotification_ShouldPreferSpecificHandler()
    {
        var source = Source.Replace("public sealed record UserCreated(string Name) : INotification;",
            "public record ABase : INotification; public sealed record UserCreated(string Name) : ABase;",
            StringComparison.Ordinal) + """

            public sealed class BaseHandler : INotificationHandler<ABase>
            {
                public ValueTask Handle(ABase notification, CancellationToken token)
                    => throw new System.InvalidOperationException();
            }
            """;
        var assembly = MediatorHarness.Run(source).Emit();
        var mediator = new DynamicMediator(assembly);
        var type = assembly.GetType("Sample.UserCreated", true)!;
        await PublishAsync(mediator.Mediator, type, Activator.CreateInstance(type, "ada")!);
        ((IEnumerable)mediator.ReadStaticField("Sample.Hooks", "Calls")!).Cast<string>()
            .Should().Equal("alpha", "beta");
    }

    private static async Task PublishAsync(IMediator mediator, Type notificationType, object notification)
    {
        var notificationPublisher = typeof(INotificationPublisher).GetMethod(nameof(INotificationPublisher.Publish))!.MakeGenericMethod(notificationType);
        var result = (ValueTask)notificationPublisher.Invoke(mediator, [notification, TestContext.Current.CancellationToken])!;
        await result;
    }
}
