// Copyright (c) ResulTus. All rights reserved.

using System.Reflection;

namespace ResulTus.Mediator.Tests;

/// <summary>
/// Allocation probe for the prototype: the cache lives in static fields and the delegate signature
/// takes the request and token, so a synchronously completing dispatch must allocate 0 B.
/// </summary>
public class MediatorAllocationTests
{
    private static int _sink;

    /// <summary>
    /// GIVEN a handler and an open generic behavior that both complete synchronously
    /// WHEN the dispatch is repeated over a warm loop
    /// THEN it allocates nothing on the heap.
    /// </summary>
    [Fact]
    public void SyncDispatch_WithOneBehavior_ShouldAllocateNothing()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Tick(string Value) : IRequest<Result<string>>;

            public sealed class TickHandler : IRequestHandler<Tick, Result<string>>
            {
                public ValueTask<Result<string>> Handle(Tick request, CancellationToken cancellationToken)
                    => new(Result<string>.Success(request.Value));
            }

            public sealed class PassThroughBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
                where TRequest : IRequest<TResponse>
            {
                public ValueTask<TResponse> Handle(TRequest request, RequestHandlerDelegate<TRequest, TResponse> next, CancellationToken cancellationToken)
                    => next(request, cancellationToken);
            }

            public static class Runner
            {
                public static int Run(IMediator mediator, IRequest<Result<string>> request)
                {
                    var response = mediator.Send<Result<string>>(request);
                    return response.IsCompletedSuccessfully && response.Result.IsSuccess ? 1 : 0;
                }
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = (IMediator)Activator.CreateInstance(
            assembly.GetType("ResulTus.Mediator.Generated.GeneratedMediator", throwOnError: true)!)!;
        var request = (IRequest<Result<string>>)Activator.CreateInstance(
            assembly.GetType("Sample.Tick", throwOnError: true)!,
            "x")!;
        var method = assembly.GetType("Sample.Runner", throwOnError: true)!
            .GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!;
        var run = (Func<IMediator, IRequest<Result<string>>, int>)Delegate.CreateDelegate(
            typeof(Func<IMediator, IRequest<Result<string>>, int>),
            method);

        for (var index = 0; index < 100; index++)
        {
            _sink += run(mediator, request);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 10_000; index++)
        {
            _sink += run(mediator, request);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        GC.KeepAlive(_sink);
        GC.KeepAlive(mediator);
        GC.KeepAlive(request);

        allocated.Should().Be(0, "a synchronously-completing generated pipeline must not allocate");
    }
}
