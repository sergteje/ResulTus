// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using ResulTus.Mediator;

[assembly: MediatorModuleSelection(typeof(SelectedModule))]

var services = new ServiceCollection().AddResulTusMediator();
using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
if (await mediator.Send(new Count(41)) != 52 || await mediator.Send(new Plain()) != 1)
    throw new InvalidOperationException("Mediator dispatch or pipeline filter failed.");

var streamMediator = scope.ServiceProvider.GetRequiredService<IStreamMediator>();
var values = new List<int>();
await foreach (var value in streamMediator.CreateStream(new StreamCount(41)))
    values.Add(value);
if (values.Count != 1 || values[0] != 42)
    throw new InvalidOperationException("Generated streaming pipeline failed.");

var collectingPublisher = scope.ServiceProvider.GetRequiredService<ICollectingNotificationPublisher>();
try
{
    await collectingPublisher.PublishCollecting(new Notice());
    throw new InvalidOperationException("Notification failure was not aggregated.");
}
catch (AggregateException failure) when (failure.InnerExceptions.Count == 1
    && failure.InnerExceptions[0].Message == "first"
    && ZNoticeSuccess.Called)
{
    // Generated collection continued after the first handler failed.
}

public sealed record Notice : INotification;

public sealed class ANoticeFailure : INotificationHandler<Notice>
{
    public ValueTask Handle(Notice notification, CancellationToken cancellationToken)
        => throw new InvalidOperationException("first");
}

public sealed class ZNoticeSuccess : INotificationHandler<Notice>
{
    public static bool Called { get; private set; }

    public ValueTask Handle(Notice notification, CancellationToken cancellationToken)
    {
        Called = true;
        return default;
    }
}

public interface ICountMarker { }
public sealed record Count(int Value) : IRequest<int>, ICountMarker;
public sealed record Plain : IRequest<int>;

public sealed class PlainHandler : IRequestHandler<Plain, int>
{
    public ValueTask<int> Handle(Plain request, CancellationToken cancellationToken) => new(1);
}

[PipelineFilter(typeof(ICountMarker))]
public sealed class SelectedBehavior<TRequest> : IPipelineBehavior<TRequest, int>
    where TRequest : IRequest<int>
{
    public async ValueTask<int> Handle(TRequest request, RequestHandlerDelegate<TRequest, int> next, CancellationToken cancellationToken)
        => 10 + await next(request, cancellationToken);
}

[MediatorModule(typeof(SelectedModule))]
public sealed class CountHandler : IRequestHandler<Count, int>
{
    public ValueTask<int> Handle(Count request, CancellationToken cancellationToken) => new(request.Value + 1);
}

// The isolated candidate package consumer must select a single handler before duplicate detection.
public sealed class SelectedModule { }
public sealed class ExcludedModule { }

[MediatorModule(typeof(ExcludedModule))]
public sealed class ExcludedCountHandler : IRequestHandler<Count, int>
{
    public ValueTask<int> Handle(Count request, CancellationToken cancellationToken) => new(-1);
}


public sealed record StreamCount(int Value) : IStreamRequest<int>;

public sealed class StreamCountHandler : IStreamRequestHandler<StreamCount, int>
{
    public async IAsyncEnumerable<int> Handle(
        StreamCount request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();
        yield return request.Value;
    }
}

[PipelineFilter(typeof(StreamCount))]
public sealed class StreamCountBehavior : IStreamPipelineBehavior<StreamCount, int>
{
    public async IAsyncEnumerable<int> Handle(
        StreamCount request,
        StreamHandlerDelegate<StreamCount, int> next,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var value in next(request, cancellationToken).WithCancellation(cancellationToken))
            yield return value + 1;
    }
}
