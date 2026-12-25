// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator.Tests;

/// <summary>Streaming contract: CreateStream forwards the handler's async enumerable.</summary>
public class MediatorStreamTests
{
    private const string Source = """
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus.Mediator;

        namespace Sample;

        public sealed record StreamPing(int Count) : IStreamRequest<int>;

        public sealed class StreamPingHandler : IStreamRequestHandler<StreamPing, int>
        {
            public async IAsyncEnumerable<int> Handle(StreamPing request, [EnumeratorCancellation] CancellationToken cancellationToken)
            {
                for (var index = 0; index < request.Count; index++)
                {
                    await Task.Yield();
                    yield return index;
                }
            }
        }
        """;

    /// <summary>
    /// GIVEN a stream request and its handler
    /// WHEN CreateStream is enumerated
    /// THEN the handler's values are yielded in order.
    /// </summary>
    [Fact]
    public async Task CreateStream_ShouldYieldHandlerValues()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly).Mediator;
        var request = (IStreamRequest<int>)Activator.CreateInstance(
            assembly.GetType("Sample.StreamPing", throwOnError: true)!,
            3)!;

        var values = new List<int>();
        await foreach (var value in ((IStreamMediator)mediator).CreateStream(request, TestContext.Current.CancellationToken))
        {
            values.Add(value);
        }

        values.Should().Equal(0, 1, 2);
    }

    /// <summary>Duplicate stream handlers are a compile-time error.</summary>
    [Fact]
    public void DuplicateStreamHandlers_ShouldReportBothNames()
    {
        var run = MediatorHarness.Run(Source + """

            public sealed class OtherHandler : IStreamRequestHandler<StreamPing, int>
            {
                public IAsyncEnumerable<int> Handle(StreamPing request, CancellationToken token)
                    => throw new System.NotSupportedException();
            }
            """);
        var error = run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMED002").Subject;
        error.GetMessage().Should().Contain("StreamPingHandler").And.Contain("OtherHandler");
    }

    /// <summary>Specific stream handlers win over alphabetically earlier ancestors.</summary>
    [Fact]
    public async Task DerivedStream_ShouldPreferSpecificHandler()
    {
        var source = Source.Replace("public sealed record StreamPing(int Count) : IStreamRequest<int>;",
            "public record ABase : IStreamRequest<int>; public sealed record StreamPing(int Count) : ABase;",
            StringComparison.Ordinal) + """

            public sealed class BaseHandler : IStreamRequestHandler<ABase, int>
            {
                public IAsyncEnumerable<int> Handle(ABase request, CancellationToken token)
                    => throw new System.InvalidOperationException();
            }
            """;
        var assembly = MediatorHarness.Run(source).Emit();
        var mediator = (IStreamMediator)new DynamicMediator(assembly).Mediator;
        var request = (IStreamRequest<int>)Activator.CreateInstance(assembly.GetType("Sample.StreamPing", true)!, 2)!;
        var values = new List<int>();
        await foreach (var value in mediator.CreateStream(request, TestContext.Current.CancellationToken))
        {
            values.Add(value);
        }

        values.Should().Equal(0, 1);
    }
}
