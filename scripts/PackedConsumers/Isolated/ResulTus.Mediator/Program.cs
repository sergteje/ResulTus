// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using ResulTus.Mediator;

[assembly: MediatorModuleSelection(typeof(SelectedModule))]

var services = new ServiceCollection().AddResulTusMediator();
using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
if (await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new Count(41)) != 42)
    throw new InvalidOperationException("Mediator dispatch failed.");

public sealed record Count(int Value) : IRequest<int>;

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
