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
