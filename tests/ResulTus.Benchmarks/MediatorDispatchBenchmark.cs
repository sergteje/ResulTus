// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Attributes;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ResulTus;
using Wolverine;
using ResulTusMediator = ResulTus.Mediator;

namespace ResulTus.Benchmarks;

/// <summary>
/// Compares the generated ResulTus mediator against MediatR 12.5.0 (the last Apache-2.0
/// release) and Wolverine's inline <c>InvokeAsync</c> dispatch. Every row returns the same
/// integer payload through <see cref="Result{T}"/>; the shared success request is warmed by
/// BenchmarkDotNet and the dispatchers are built once in <see cref="Setup"/>.
/// </summary>
[MemoryDiagnoser]
public class MediatorDispatchBenchmark
{
    private ServiceProvider _provider = null!;
    private ResulTusMediator.IMediator _resulTusMediator = null!;
    private MediatR.IMediator _mediatR = null!;
    private IHost _wolverineHost = null!;
    private IMessageBus _wolverineBus = null!;

    private ResulTusMediatorPing _resulTusRequest = null!;
    private ResulTusMediatorBehavedPing _resulTusBehavedRequest = null!;
    private ResulTusMediatorStructPing _resulTusStructRequest;
    private ResulTusMediatorFailPing _resulTusFailRequest = null!;
    private MediatRPing _mediatRRequest = null!;
    private MediatRBehavedPing _mediatRBehavedRequest = null!;
    private MediatRFailPing _mediatRFailRequest = null!;
    private WolverinePing _wolverineRequest = null!;

    [GlobalSetup]
    public void Setup()
    {
        var services = new ServiceCollection();
        services.AddResulTusMediator();
        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssemblyContaining<MediatorDispatchBenchmark>();
            configuration.AddBehavior<MediatRPassThroughBehavior>();
        });
        _provider = services.BuildServiceProvider();

        _resulTusMediator = _provider.GetRequiredService<ResulTusMediator.IMediator>();
        _mediatR = _provider.GetRequiredService<MediatR.IMediator>();

        _resulTusRequest = new ResulTusMediatorPing(42);
        _resulTusBehavedRequest = new ResulTusMediatorBehavedPing(42);
        _resulTusStructRequest = new ResulTusMediatorStructPing(42);
        _resulTusFailRequest = new ResulTusMediatorFailPing();
        _mediatRRequest = new MediatRPing(42);
        _mediatRBehavedRequest = new MediatRBehavedPing(42);
        _mediatRFailRequest = new MediatRFailPing();
        _wolverineRequest = new WolverinePing(42);

        _wolverineHost = Host.CreateDefaultBuilder()
            .UseWolverine(options =>
            {
                options.RestoreV6Defaults();
                options.Discovery.IncludeAssembly(typeof(MediatorDispatchBenchmark).Assembly);
            })
            .Build();
        _wolverineHost.StartAsync().GetAwaiter().GetResult();
        _wolverineBus = _wolverineHost.Services.GetRequiredService<IMessageBus>();
        VerifyDispatch();
    }

    // Correctness witnesses run only in setup. Both measured behavior paths retain the
    // same nullable callback check, with no callback or counter active while timing.
    private void VerifyDispatch()
    {
        var resulTusCalls = 0;
        var mediatRCalls = 0;
        ResulTusMediatorPassThroughBehavior.Witness = () => resulTusCalls++;
        MediatRPassThroughBehavior.Witness = () => mediatRCalls++;
        try
        {
            RequireSuccess(Completed(_resulTusMediator.Send(_resulTusRequest)));
            RequireSuccess(Completed(_resulTusMediator.Send<ResulTusMediatorStructPing, Result<int>>(_resulTusStructRequest)));
            RequireFailure(Completed(_resulTusMediator.Send(_resulTusFailRequest)));
            RequireSuccess(_mediatR.Send(_mediatRRequest).GetAwaiter().GetResult());
            RequireFailure(_mediatR.Send(_mediatRFailRequest).GetAwaiter().GetResult());
            RequireSuccess(_wolverineBus.InvokeAsync<Result<int>>(_wolverineRequest).GetAwaiter().GetResult());
            RequireCalls(0, 0);

            RequireSuccess(Completed(_resulTusMediator.Send(_resulTusBehavedRequest)));
            RequireCalls(1, 0);
            RequireSuccess(_mediatR.Send(_mediatRBehavedRequest).GetAwaiter().GetResult());
            RequireCalls(1, 1);
            Console.WriteLine("Mediator fixture verified: six bare outcomes and two single-behavior outcomes.");
        }
        finally
        {
            ResulTusMediatorPassThroughBehavior.Witness = null;
            MediatRPassThroughBehavior.Witness = null;
        }

        void RequireCalls(int expectedResulTus, int expectedMediatR)
        {
            if (resulTusCalls != expectedResulTus || mediatRCalls != expectedMediatR)
                throw new InvalidOperationException("Mediator fixture executed an unexpected number of behaviors.");
        }
    }

    private static Result<int> Completed(ValueTask<Result<int>> response)
        => response.IsCompletedSuccessfully
            ? response.Result
            : throw new InvalidOperationException("Mediator fixture expected a synchronously completed result.");

    private static void RequireSuccess(Result<int> response)
    {
        if (!response.TryGetValue(out var value) || value != 42)
            throw new InvalidOperationException("Mediator fixture expected the success payload 42.");
    }

    private static void RequireFailure(Result<int> response)
    {
        if (!response.TryGetError(out var error) || error != Error.NotFound("BENCH_FAILURE"))
            throw new InvalidOperationException("Mediator fixture expected the fixed NotFound error.");
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _provider.Dispose();
        _wolverineHost.StopAsync().GetAwaiter().GetResult();
        _wolverineHost.Dispose();
    }

    // ---- ResulTus.Mediator -----------------------------------------------------------------

    [Benchmark(Baseline = true)]
    public int ResulTusMediator_Send_Success()
    {
        var response = _resulTusMediator.Send(_resulTusRequest);
        return response.IsCompletedSuccessfully && response.Result.TryGetValue(out var value) ? value : -1;
    }

    [Benchmark]
    public int ResulTusMediator_Send_WithBehavior()
    {
        var response = _resulTusMediator.Send(_resulTusBehavedRequest);
        return response.IsCompletedSuccessfully && response.Result.TryGetValue(out var value) ? value : -1;
    }

    [Benchmark]
    public int ResulTusMediator_Send_StructRequest()
    {
        var response = _resulTusMediator.Send<ResulTusMediatorStructPing, Result<int>>(_resulTusStructRequest);
        return response.IsCompletedSuccessfully && response.Result.TryGetValue(out var value) ? value : -1;
    }

    [Benchmark]
    public int ResulTusMediator_Send_Failure()
    {
        var response = _resulTusMediator.Send(_resulTusFailRequest);
        return response.IsCompletedSuccessfully && response.Result.IsFailure ? 0 : -1;
    }

    // ---- MediatR 12.5.0 --------------------------------------------------------------------

    [Benchmark]
    public int MediatR_Send_Success()
        => _mediatR.Send(_mediatRRequest).GetAwaiter().GetResult().GetValueOrDefault();

    [Benchmark]
    public int MediatR_Send_WithBehavior()
        => _mediatR.Send(_mediatRBehavedRequest).GetAwaiter().GetResult().GetValueOrDefault();

    [Benchmark]
    public int MediatR_Send_Failure()
        => _mediatR.Send(_mediatRFailRequest).GetAwaiter().GetResult().IsFailure ? 0 : -1;

    // ---- Wolverine -------------------------------------------------------------------------

    [Benchmark]
    public int Wolverine_InvokeAsync_Success()
        => _wolverineBus.InvokeAsync<Result<int>>(_wolverineRequest).GetAwaiter().GetResult().GetValueOrDefault();
}

// ---- Requests and handlers (ResulTus.Mediator) ---------------------------------------------

public sealed record ResulTusMediatorPing(int Value) : ResulTusMediator.IRequest<Result<int>>;

public sealed class ResulTusMediatorPingHandler : ResulTusMediator.IRequestHandler<ResulTusMediatorPing, Result<int>>
{
    public ValueTask<Result<int>> Handle(ResulTusMediatorPing request, CancellationToken cancellationToken)
        => new(Result<int>.Success(request.Value));
}

public sealed record ResulTusMediatorBehavedPing(int Value) : ResulTusMediator.IRequest<Result<int>>;

public sealed class ResulTusMediatorBehavedPingHandler : ResulTusMediator.IRequestHandler<ResulTusMediatorBehavedPing, Result<int>>
{
    public ValueTask<Result<int>> Handle(ResulTusMediatorBehavedPing request, CancellationToken cancellationToken)
        => new(Result<int>.Success(request.Value));
}

public sealed class ResulTusMediatorPassThroughBehavior : ResulTusMediator.IPipelineBehavior<ResulTusMediatorBehavedPing, Result<int>>
{
    internal static Action? Witness { get; set; }

    public ValueTask<Result<int>> Handle(
        ResulTusMediatorBehavedPing request,
        ResulTusMediator.RequestHandlerDelegate<ResulTusMediatorBehavedPing, Result<int>> next,
        CancellationToken cancellationToken)
    {
        Witness?.Invoke();
        return next(request, cancellationToken);
    }
}

public readonly record struct ResulTusMediatorStructPing(int Value) : ResulTusMediator.IRequest<Result<int>>;

public sealed class ResulTusMediatorStructPingHandler : ResulTusMediator.IRequestHandler<ResulTusMediatorStructPing, Result<int>>
{
    public ValueTask<Result<int>> Handle(ResulTusMediatorStructPing request, CancellationToken cancellationToken)
        => new(Result<int>.Success(request.Value));
}

public sealed record ResulTusMediatorFailPing : ResulTusMediator.IRequest<Result<int>>;

public sealed class ResulTusMediatorFailPingHandler : ResulTusMediator.IRequestHandler<ResulTusMediatorFailPing, Result<int>>
{
    public ValueTask<Result<int>> Handle(ResulTusMediatorFailPing request, CancellationToken cancellationToken)
        => new(Result<int>.Failure(Error.NotFound("BENCH_FAILURE")));
}

// ---- Requests and handlers (MediatR) -------------------------------------------------------

public sealed record MediatRPing(int Value) : IRequest<Result<int>>;

public sealed class MediatRPingHandler : IRequestHandler<MediatRPing, Result<int>>
{
    public Task<Result<int>> Handle(MediatRPing request, CancellationToken cancellationToken)
        => Task.FromResult(Result<int>.Success(request.Value));
}

public sealed record MediatRBehavedPing(int Value) : IRequest<Result<int>>;

public sealed class MediatRBehavedPingHandler : IRequestHandler<MediatRBehavedPing, Result<int>>
{
    public Task<Result<int>> Handle(MediatRBehavedPing request, CancellationToken cancellationToken)
        => Task.FromResult(Result<int>.Success(request.Value));
}

public sealed class MediatRPassThroughBehavior : IPipelineBehavior<MediatRBehavedPing, Result<int>>
{
    internal static Action? Witness { get; set; }

    public Task<Result<int>> Handle(
        MediatRBehavedPing request,
        RequestHandlerDelegate<Result<int>> next,
        CancellationToken cancellationToken)
    {
        Witness?.Invoke();
        return next();
    }
}

public sealed record MediatRFailPing : IRequest<Result<int>>;

public sealed class MediatRFailPingHandler : IRequestHandler<MediatRFailPing, Result<int>>
{
    public Task<Result<int>> Handle(MediatRFailPing request, CancellationToken cancellationToken)
        => Task.FromResult(Result<int>.Failure(Error.NotFound("BENCH_FAILURE")));
}

// ---- Request and handler (Wolverine) -------------------------------------------------------

public sealed record WolverinePing(int Value);

public sealed class WolverinePingHandler
{
    public Task<Result<int>> Handle(WolverinePing message, CancellationToken cancellationToken)
        => Task.FromResult(Result<int>.Success(message.Value));
}
