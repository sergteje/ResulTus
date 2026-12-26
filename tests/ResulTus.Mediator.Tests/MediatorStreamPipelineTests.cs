// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator.Tests;

/// <summary>Generated stream pipelines are selective, lazy, and dispose the active sequence.</summary>
public class MediatorStreamPipelineTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus.Mediator;

        [assembly: MediatorModuleSelection(typeof(Sample.Excluded), false)]

        namespace Sample;

        public sealed class Excluded { }
        public interface ISelected { }
        public sealed record Read(int Count) : IStreamRequest<int>, ISelected;
        public sealed record Plain : IStreamRequest<string>;
        public static class Trace
        {
            public static string Log = "";
            public static CancellationToken Token;
            public static bool Disposed;
        }

        public sealed class ReadHandler : IStreamRequestHandler<Read, int>
        {
            public async IAsyncEnumerable<int> Handle(Read request, [EnumeratorCancellation] CancellationToken token)
            {
                Trace.Log += "H";
                Trace.Token = token;
                try
                {
                    for (int i = 0; i < request.Count; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        await Task.Yield();
                        if (i == 1 && request.Count == 3)
                            throw new InvalidOperationException("original");
                        yield return i;
                    }
                }
                finally { Trace.Disposed = true; }
            }
        }

        public sealed class PlainHandler : IStreamRequestHandler<Plain, string>
        {
            public async IAsyncEnumerable<string> Handle(Plain request, [EnumeratorCancellation] CancellationToken token)
            {
                await Task.Yield();
                yield return "plain";
            }
        }

        [PipelineBehavior(-10), PipelineFilter(typeof(ISelected))]
        public sealed class Outer<TRequest, TResponse> : IStreamPipelineBehavior<TRequest, TResponse>
            where TRequest : IStreamRequest<TResponse>
        {
            public IAsyncEnumerable<TResponse> Handle(TRequest request, StreamHandlerDelegate<TRequest, TResponse> next, CancellationToken token)
            {
                Trace.Log += "O";
                return next(request, token);
            }
        }

        [PipelineBehavior(10)]
        public sealed class Inner : IStreamPipelineBehavior<Read, int>
        {
            public async IAsyncEnumerable<int> Handle(Read request, StreamHandlerDelegate<Read, int> next,
                [EnumeratorCancellation] CancellationToken token)
            {
                Trace.Log += "I";
                await foreach (var value in next(request, token).WithCancellation(token))
                    yield return value + 10;
            }
        }

        public sealed class WrongElement<TRequest, TResponse> : IStreamPipelineBehavior<TRequest, TResponse>
            where TRequest : IStreamRequest<TResponse> where TResponse : struct
        {
            public IAsyncEnumerable<TResponse> Handle(TRequest request, StreamHandlerDelegate<TRequest, TResponse> next, CancellationToken token)
            {
                Trace.Log += "W";
                return next(request, token);
            }
        }

        [MediatorModule(typeof(Excluded))]
        public sealed class ExcludedBehavior : IStreamPipelineBehavior<Read, int>
        {
            public ExcludedBehavior() => throw new InvalidOperationException("excluded");
            public IAsyncEnumerable<int> Handle(Read request, StreamHandlerDelegate<Read, int> next, CancellationToken token)
                => next(request, token);
        }
        """;

    /// <summary>GIVEN pipeline components WHEN enumerated THEN the ordered chain transforms values lazily.</summary>
    [Fact]
    public async Task StreamPipeline_ShouldBeLazyOrderedAndSelective()
    {
        var run = MediatorHarness.Run(Source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        var instance = new DynamicMediator(assembly);
        var mediator = (IStreamMediator)instance.Mediator;
        var request = (IStreamRequest<int>)Activator.CreateInstance(assembly.GetType("Sample.Read", true)!, 2)!;
        var stream = mediator.CreateStream(request, TestContext.Current.CancellationToken);
        instance.ReadStaticField("Sample.Trace", "Log").Should().Be("");
        await using (var enumerator = stream.GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            instance.ReadStaticField("Sample.Trace", "Log").Should().Be("");
            (await enumerator.MoveNextAsync()).Should().BeTrue();
            enumerator.Current.Should().Be(10);
            instance.ReadStaticField("Sample.Trace", "Log").Should().Be("OWIH");
            (await enumerator.MoveNextAsync()).Should().BeTrue();
            enumerator.Current.Should().Be(11);
            (await enumerator.MoveNextAsync()).Should().BeFalse();
        }

        instance.ReadStaticField("Sample.Trace", "Disposed").Should().Be(true);
        var plain = (IStreamRequest<string>)Activator.CreateInstance(assembly.GetType("Sample.Plain", true)!)!;
        await foreach (var value in mediator.CreateStream(plain, TestContext.Current.CancellationToken))
            value.Should().Be("plain");
        instance.ReadStaticField("Sample.Trace", "Log").Should().Be("OWIH");
        run.Text.Should().NotContain("GetRequiredService<global::Sample.ExcludedBehavior>");
        run.Text.Should().NotContain("global::Sample.WrongElement<global::Sample.Plain");
    }

    /// <summary>GIVEN an active stream WHEN the caller stops early THEN downstream finally executes.</summary>
    [Fact]
    public async Task Break_ShouldDisposeUpstream()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var instance = new DynamicMediator(assembly);
        var request = (IStreamRequest<int>)Activator.CreateInstance(assembly.GetType("Sample.Read", true)!, 10)!;
        await foreach (var value in ((IStreamMediator)instance.Mediator).CreateStream(request, TestContext.Current.CancellationToken))
        {
            value.Should().Be(10);
            break;
        }

        instance.ReadStaticField("Sample.Trace", "Disposed").Should().Be(true);
    }

    /// <summary>Both dispatch and enumeration cancellation abort enumeration without converting the exception.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancellation_ShouldCombineBothTokensAndDispose(bool cancelDispatch)
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var instance = new DynamicMediator(assembly);
        var request = (IStreamRequest<int>)Activator.CreateInstance(assembly.GetType("Sample.Read", true)!, 10)!;
        using var dispatch = new CancellationTokenSource();
        using var consumer = new CancellationTokenSource();
        await using var enumerator = ((IStreamMediator)instance.Mediator).CreateStream(request, dispatch.Token)
            .GetAsyncEnumerator(consumer.Token);
        (await enumerator.MoveNextAsync()).Should().BeTrue();
        var effective = (CancellationToken)instance.ReadStaticField("Sample.Trace", "Token")!;
        effective.IsCancellationRequested.Should().BeFalse();
        (cancelDispatch ? dispatch : consumer).Cancel();
        effective.IsCancellationRequested.Should().BeTrue();
        Func<Task> move = async () => await enumerator.MoveNextAsync();
        await move.Should().ThrowAsync<OperationCanceledException>();
        instance.ReadStaticField("Sample.Trace", "Disposed").Should().Be(true);
    }

    /// <summary>GIVEN cancellation before the first move THEN the opted-in chain is not called.</summary>
    [Fact]
    public async Task PreCanceled_ShouldNotInvokeChain()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var instance = new DynamicMediator(assembly);
        var request = (IStreamRequest<int>)Activator.CreateInstance(assembly.GetType("Sample.Read", true)!, 3)!;
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await using var enumerator = ((IStreamMediator)instance.Mediator).CreateStream(request, TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(cancellation.Token);
        Func<Task> move = async () => await enumerator.MoveNextAsync();
        await move.Should().ThrowAsync<OperationCanceledException>();
        instance.ReadStaticField("Sample.Trace", "Log").Should().Be("");
    }

    /// <summary>GIVEN a stream that fails during enumeration THEN observe the original exception and disposal.</summary>
    [Fact]
    public async Task Fault_ShouldPropagateWithoutConversion()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var instance = new DynamicMediator(assembly);
        var request = (IStreamRequest<int>)Activator.CreateInstance(assembly.GetType("Sample.Read", true)!, 3)!;
        await using var enumerator = ((IStreamMediator)instance.Mediator).CreateStream(request, TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await enumerator.MoveNextAsync()).Should().BeTrue();
        Func<Task> move = async () => await enumerator.MoveNextAsync();
        await move.Should().ThrowAsync<InvalidOperationException>().WithMessage("original");
        instance.ReadStaticField("Sample.Trace", "Disposed").Should().Be(true);
    }

    /// <summary>Cancellation reaches an in-flight MoveNextAsync, not merely the next iteration.</summary>
    [Fact]
    public async Task PendingMove_ShouldObserveConsumerCancellation()
    {
        var source = Source.Replace("public static bool Disposed;", """
            public static bool Disposed;
            public static readonly TaskCompletionSource<bool> Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            """, StringComparison.Ordinal).Replace("await Task.Yield();", """
            Trace.Started.TrySetResult(true);
            await Task.Delay(Timeout.Infinite, token);
            """, StringComparison.Ordinal);
        var assembly = MediatorHarness.Run(source).Emit();
        var instance = new DynamicMediator(assembly);
        var request = (IStreamRequest<int>)Activator.CreateInstance(assembly.GetType("Sample.Read", true)!, 1)!;
        using var cancellation = new CancellationTokenSource();
        await using var enumerator = ((IStreamMediator)instance.Mediator).CreateStream(request, TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(cancellation.Token);
        var pending = enumerator.MoveNextAsync().AsTask();
        var started = (TaskCompletionSource<bool>)instance.ReadStaticField("Sample.Trace", "Started")!;
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        Func<Task> move = () => pending.WaitAsync(TestContext.Current.CancellationToken);
        await move.Should().ThrowAsync<OperationCanceledException>();
        instance.ReadStaticField("Sample.Trace", "Disposed").Should().Be(true);
    }

    /// <summary>GIVEN a behavior that stops upstream THEN its disposal runs before the stream completes.</summary>
    [Fact]
    public async Task ShorteningBehavior_ShouldDisposeUpstream()
    {
        var source = Source.Replace("yield return value + 10;", """
            {
                yield return value + 10;
                yield break;
            }
            """, StringComparison.Ordinal);
        var assembly = MediatorHarness.Run(source).Emit();
        var instance = new DynamicMediator(assembly);
        var request = (IStreamRequest<int>)Activator.CreateInstance(assembly.GetType("Sample.Read", true)!, 3)!;
        var values = new List<int>();
        await foreach (var value in ((IStreamMediator)instance.Mediator).CreateStream(request, TestContext.Current.CancellationToken))
            values.Add(value);

        values.Should().Equal(10);
        instance.ReadStaticField("Sample.Trace", "Disposed").Should().Be(true);
    }

    /// <summary>Empty streams stay empty and release upstream resources.</summary>
    [Fact]
    public async Task EmptyStream_ShouldCompleteNormally()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var instance = new DynamicMediator(assembly);
        var request = (IStreamRequest<int>)Activator.CreateInstance(assembly.GetType("Sample.Read", true)!, 0)!;
        await using var enumerator = ((IStreamMediator)instance.Mediator).CreateStream(request, TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await enumerator.MoveNextAsync()).Should().BeFalse();
        instance.ReadStaticField("Sample.Trace", "Disposed").Should().Be(true);
    }

    /// <summary>A public behavior in a referenced assembly closes over the consuming request.</summary>
    [Fact]
    public async Task ReferencedBehavior_ShouldBeDiscoveredAndClosed()
    {
        const string libraryName = "StreamPipelineReferenced";
        var image = MediatorHarness.EmitLibrary(libraryName, """
            using System.Collections.Generic;
            using System.Threading;
            using ResulTus.Mediator;
            namespace StreamLibrary;
            public sealed class Pass<TRequest, TResponse> : IStreamPipelineBehavior<TRequest, TResponse>
                where TRequest : IStreamRequest<TResponse>
            {
                public IAsyncEnumerable<TResponse> Handle(TRequest request, StreamHandlerDelegate<TRequest, TResponse> next, CancellationToken token)
                    => next(request, token);
            }
            """);
        MediatorHarness.LoadDynamic(libraryName, image);
        var run = MediatorHarness.Run(Source, (libraryName, image));
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("global::StreamLibrary.Pass<global::Sample.Read,");
        var assembly = run.Emit();
        var instance = new DynamicMediator(assembly);
        var request = (IStreamRequest<int>)Activator.CreateInstance(assembly.GetType("Sample.Read", true)!, 1)!;
        await using var enumerator = ((IStreamMediator)instance.Mediator).CreateStream(request, TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await enumerator.MoveNextAsync()).Should().BeTrue();
        enumerator.Current.Should().Be(10);
    }

    /// <summary>An invalid filter on a stream behavior is diagnosed rather than silently broadened.</summary>
    [Fact]
    public void ContradictoryFilter_ShouldReportInvalidPipelineFilter()
    {
        var run = MediatorHarness.Run(Source.Replace("[PipelineBehavior(10)]",
            "[PipelineBehavior(10), PipelineFilter(typeof(Read)), PipelineFilter(typeof(Read), false)]",
            StringComparison.Ordinal));
        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMED007");
    }

    /// <summary>Unsupported multiple stream behavior roles produce an explicit diagnostic.</summary>
    [Fact]
    public void AmbiguousBehavior_ShouldReportUnsupportedShape()
    {
        var run = MediatorHarness.Run(Source + """

            public sealed class Ambiguous : IStreamPipelineBehavior<Read, int>, IStreamPipelineBehavior<Plain, string>
            {
                public IAsyncEnumerable<int> Handle(Read request, StreamHandlerDelegate<Read, int> next, CancellationToken token)
                    => next(request, token);
                public IAsyncEnumerable<string> Handle(Plain request, StreamHandlerDelegate<Plain, string> next, CancellationToken token)
                    => next(request, token);
            }
            """);
        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMED003" && d.GetMessage().Contains("IStreamPipelineBehavior", StringComparison.Ordinal));
    }
}
