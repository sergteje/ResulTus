// Copyright (c) ResulTus. All rights reserved.

using System.Collections;
using System.Reflection;

namespace ResulTus.Mediator.Tests;

/// <summary>Opt-in sequential collection observes every eligible subscriber without changing Publish.</summary>
public class MediatorCollectingNotificationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus.Mediator;

        namespace Sample;

        public sealed record Event : INotification;
        public sealed record Lonely : INotification;
        public sealed class ExcludedModule { }

        public static class Hooks
        {
            public static readonly List<string> Calls = new();
            public static readonly List<object> Instances = new();
            public static readonly Exception First = new InvalidOperationException("first");
            public static readonly Exception Second = new ArgumentException("second");
            public static Action? DuringAlpha;
            public static bool Fail = true;
            public static bool CancelInside;
        }

        public sealed class Alpha : INotificationHandler<Event>
        {
            public ValueTask Handle(Event notification, CancellationToken token)
            {
                Hooks.Calls.Add("alpha");
                Hooks.Instances.Add(this);
                Hooks.DuringAlpha?.Invoke();
                if (Hooks.CancelInside) throw new OperationCanceledException("handler cancelled");
                if (Hooks.Fail) throw Hooks.First;
                return default;
            }
        }

        public sealed class Beta : INotificationHandler<Event>
        {
            public async ValueTask Handle(Event notification, CancellationToken token)
            {
                Hooks.Calls.Add("beta");
                await Task.Yield();
                if (Hooks.Fail) throw Hooks.Second;
            }
        }

        public sealed class Gamma : INotificationHandler<Event>
        {
            public ValueTask Handle(Event notification, CancellationToken token)
            {
                Hooks.Calls.Add("gamma");
                return default;
            }
        }

        [MediatorModule(typeof(ExcludedModule))]
        public sealed class ZExcluded : INotificationHandler<Event>
        {
            public ValueTask Handle(Event notification, CancellationToken token)
            {
                Hooks.Calls.Add("excluded");
                return default;
            }
        }
        """;

    private static readonly string SelectedSource = Source.Replace(
        "namespace Sample;",
        "[assembly: MediatorModuleSelection(typeof(Sample.ExcludedModule), false)]\nnamespace Sample;",
        StringComparison.Ordinal);

    /// <summary>A synchronous and asynchronous exception retain identity and order; a later handler still runs.</summary>
    [Fact]
    public async Task GivenTwoFailures_WhenCollecting_ThenBothAreAggregatedAndLaterHandlerRuns()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);
        var publisher = (ICollectingNotificationPublisher)mediator.Mediator;

        var failure = await Assert.ThrowsAsync<AggregateException>(async () =>
            await publisher.PublishCollecting(CreateNotification(assembly, "Event"), TestContext.Current.CancellationToken));

        failure.InnerExceptions.Should().HaveCount(2);
        failure.InnerExceptions[0].Should().BeSameAs(mediator.ReadStaticField("Sample.Hooks", "First"));
        failure.InnerExceptions[1].Should().BeSameAs(mediator.ReadStaticField("Sample.Hooks", "Second"));
        Calls(assembly).Should().Equal("alpha", "beta", "gamma", "excluded");
    }

    /// <summary>The established publication API still stops on the original first failure.</summary>
    [Fact]
    public async Task GivenFailure_WhenPublishingNormally_ThenTheFirstFailureStopsDispatch()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);
        var publisher = (INotificationPublisher)mediator.Mediator;

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await publisher.Publish(CreateNotification(assembly, "Event"), TestContext.Current.CancellationToken));

        failure.Should().BeSameAs(mediator.ReadStaticField("Sample.Hooks", "First"));
        Calls(assembly).Should().Equal("alpha");
    }

    /// <summary>A known notification with no handlers completes normally.</summary>
    [Fact]
    public async Task GivenNoSubscribers_WhenCollecting_ThenPublicationCompletes()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var publisher = (ICollectingNotificationPublisher)new DynamicMediator(assembly).Mediator;
        await publisher.PublishCollecting(CreateNotification(assembly, "Lonely"), TestContext.Current.CancellationToken);
        Calls(assembly).Should().BeEmpty();
    }

    /// <summary>Pre-cancellation runs no listeners, including for a notification with no subscribers.</summary>
    [Theory]
    [InlineData("Event")]
    [InlineData("Lonely")]
    public async Task GivenPreCancelledToken_WhenCollecting_ThenCancellationPropagates(string typeName)
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var publisher = (ICollectingNotificationPublisher)new DynamicMediator(assembly).Mediator;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cts.Cancel();

        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await publisher.PublishCollecting(CreateNotification(assembly, typeName), cts.Token));

        failure.CancellationToken.Should().Be(cts.Token);
        Calls(assembly).Should().BeEmpty();
    }

    /// <summary>Even a handler ignoring cancellation cannot cause the next subscriber to run.</summary>
    [Fact]
    public async Task GivenCancellationDuringHandler_WhenCollecting_ThenNoLaterHandlerRuns()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var publisher = (ICollectingNotificationPublisher)new DynamicMediator(assembly).Mediator;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        SetHook(assembly, "DuringAlpha", (Action)cts.Cancel);
        SetHook(assembly, "Fail", false);

        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await publisher.PublishCollecting(CreateNotification(assembly, "Event"), cts.Token));

        failure.CancellationToken.Should().Be(cts.Token);
        Calls(assembly).Should().Equal("alpha");
    }

    /// <summary>Cancellation signalled by a handler, even independently of the caller token, is control flow.</summary>
    [Fact]
    public async Task GivenHandlerCancellation_WhenCollecting_ThenCancellationIsNotAggregated()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var publisher = (ICollectingNotificationPublisher)new DynamicMediator(assembly).Mediator;
        SetHook(assembly, "CancelInside", true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await publisher.PublishCollecting(CreateNotification(assembly, "Event"), TestContext.Current.CancellationToken));

        Calls(assembly).Should().Equal("alpha");
    }

    /// <summary>Module filtering is shared and the real container respects the requested lifetime.</summary>
    [Theory]
    [InlineData(ServiceLifetime.Singleton)]
    [InlineData(ServiceLifetime.Scoped)]
    [InlineData(ServiceLifetime.Transient)]
    public async Task GivenModuleSelectionAndLifetime_WhenCollecting_ThenOnlyEligibleHandlersRun(ServiceLifetime lifetime)
    {
        var assembly = MediatorHarness.Run(SelectedSource).Emit();
        SetHook(assembly, "Fail", false);
        var services = new ServiceCollection();
        var extension = assembly.GetType("Microsoft.Extensions.DependencyInjection.ResulTusMediatorServiceCollectionExtensions", true)!
            .GetMethod("AddResulTusMediator", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
        extension.Invoke(null, [services, lifetime]);

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<ICollectingNotificationPublisher>();
        var next = firstScope.ServiceProvider.GetRequiredService<ICollectingNotificationPublisher>();
        var other = secondScope.ServiceProvider.GetRequiredService<ICollectingNotificationPublisher>();

        if (lifetime == ServiceLifetime.Transient)
        {
            next.Should().NotBeSameAs(first);
        }
        else
        {
            next.Should().BeSameAs(first);
        }

        if (lifetime == ServiceLifetime.Singleton)
        {
            other.Should().BeSameAs(first);
        }
        else
        {
            other.Should().NotBeSameAs(first);
        }

        var notification = CreateNotification(assembly, "Event");
        await first.PublishCollecting(notification, TestContext.Current.CancellationToken);
        await next.PublishCollecting(notification, TestContext.Current.CancellationToken);
        await other.PublishCollecting(notification, TestContext.Current.CancellationToken);
        Calls(assembly).Should().Equal("alpha", "beta", "gamma", "alpha", "beta", "gamma", "alpha", "beta", "gamma");
        var instances = ((IEnumerable)assembly.GetType("Sample.Hooks", true)!.GetField("Instances")!.GetValue(null)!).Cast<object>().ToArray();
        if (lifetime == ServiceLifetime.Transient)
        {
            instances[1].Should().NotBeSameAs(instances[0]);
        }
        else
        {
            instances[1].Should().BeSameAs(instances[0]);
        }

        if (lifetime == ServiceLifetime.Singleton)
        {
            instances[2].Should().BeSameAs(instances[0]);
        }
        else
        {
            instances[2].Should().NotBeSameAs(instances[0]);
        }
    }

    /// <summary>A newer generator can still compile the old runtime contract without an opt-in interface.</summary>
    [Fact]
    public void GivenOldRuntimeContract_WhenGenerating_ThenTheEstablishedPublisherStillCompiles()
    {
        const string oldRuntime = """
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;
            namespace ResulTus.Mediator
            {
                public interface IRequest<TResponse> { }
                public interface IMediator
                {
                    ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken token = default);
                    ValueTask<TResponse> Send<TRequest, TResponse>(TRequest request, CancellationToken token = default)
                        where TRequest : IRequest<TResponse>;
                }
                public interface INotification { }
                public interface INotificationHandler<TNotification> where TNotification : INotification
                {
                    ValueTask Handle(TNotification notification, CancellationToken token);
                }
                public interface INotificationPublisher
                {
                    ValueTask Publish<TNotification>(TNotification notification, CancellationToken token = default)
                        where TNotification : INotification;
                }
                public interface IStreamRequest<TResponse> { }
                public interface IStreamMediator
                {
                    IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken token = default);
                }
            }

            namespace Sample
            {
                public sealed record Notice : ResulTus.Mediator.INotification;
                public sealed class Handler : ResulTus.Mediator.INotificationHandler<Notice>
                {
                    public ValueTask Handle(Notice notice, CancellationToken token) => default;
                }
            }
            """;

        var run = MediatorHarness.RunWithoutMediatorRuntime(oldRuntime);
        run.ShouldCompile();
        run.Text.Should().Contain("INotificationPublisher");
        run.Text.Should().NotContain("ICollectingNotificationPublisher");
        run.Text.Should().NotContain("PublishCollecting");
    }

    private static INotification CreateNotification(Assembly assembly, string name)
        => (INotification)Activator.CreateInstance(assembly.GetType("Sample." + name, true)!)!;

    private static IEnumerable<string> Calls(Assembly assembly)
        => ((IEnumerable)assembly.GetType("Sample.Hooks", true)!.GetField("Calls")!.GetValue(null)!).Cast<string>();

    private static void SetHook(Assembly assembly, string field, object value)
        => assembly.GetType("Sample.Hooks", true)!.GetField(field)!.SetValue(null, value);
}
