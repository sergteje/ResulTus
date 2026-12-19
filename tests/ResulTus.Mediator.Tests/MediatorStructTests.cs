// Copyright (c) ResulTus. All rights reserved.

using System.Reflection;

namespace ResulTus.Mediator.Tests;

/// <summary>
/// Value-type request contract: the generic Send overload dispatches a struct request without
/// boxing it and without allocating on the synchronously-completing path.
/// </summary>
public class MediatorStructTests
{
    private static int _sink;

    private const string Source = """
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus;
        using ResulTus.Mediator;

        namespace Sample;

        public readonly record struct Count(int Value) : IRequest<Result<int>>;

        public sealed class CountHandler : IRequestHandler<Count, Result<int>>
        {
            public ValueTask<Result<int>> Handle(Count request, CancellationToken cancellationToken)
                => new(Result<int>.Success(request.Value + 1));
        }

        public static class Runner
        {
            public static int Run(IMediator mediator, int value)
            {
                var response = mediator.Send<Count, Result<int>>(new Count(value));
                return response.IsCompletedSuccessfully && response.Result.IsSuccess
                    ? response.Result.GetValueOrDefault()
                    : -1;
            }
        }
        """;

    /// <summary>
    /// GIVEN a struct request, its handler and the generated mediator
    /// WHEN Send&lt;TRequest, TResponse&gt; is called with explicit type arguments
    /// THEN the handler result is returned.
    /// </summary>
    [Fact]
    public void Send_WithAStructRequest_ShouldReturnTheHandlerResult()
    {
        var run = CreateRunner(out var mediator);

        run(mediator, 41).Should().Be(42);
    }

    /// <summary>
    /// GIVEN the same struct dispatch
    /// WHEN it is repeated over a warm loop
    /// THEN it allocates nothing on the heap.
    /// </summary>
    [Fact]
    public void Send_WithAStructRequest_ShouldAllocateNothing()
    {
        var run = CreateRunner(out var mediator);

        for (var index = 0; index < 100; index++)
        {
            _sink += run(mediator, 1);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 10_000; index++)
        {
            _sink += run(mediator, 1);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        GC.KeepAlive(_sink);
        GC.KeepAlive(mediator);

        allocated.Should().Be(0, "a synchronously-completing struct dispatch must not allocate");
    }

    private static Func<IMediator, int, int> CreateRunner(out IMediator mediator)
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        mediator = new DynamicMediator(assembly).Mediator;
        var method = assembly.GetType("Sample.Runner", throwOnError: true)!
            .GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!;
        return (Func<IMediator, int, int>)Delegate.CreateDelegate(typeof(Func<IMediator, int, int>), method);
    }
}
