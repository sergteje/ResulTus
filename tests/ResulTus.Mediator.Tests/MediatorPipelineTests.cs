// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator.Tests;

/// <summary>
/// Behavioural contract of the generated pipeline: dispatch, behavior execution, ordering,
/// short-circuiting, cancellation and Result flow.
/// </summary>
public class MediatorPipelineTests
{
    /// <summary>
    /// GIVEN one request, one handler and one open generic behavior
    /// WHEN the request is sent through the generated mediator
    /// THEN the behavior runs once and the handler's success response is returned.
    /// </summary>
    [Fact]
    public async Task Send_WithOneOpenGenericBehavior_ShouldRunBehaviorAndHandler()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Echo(string Value) : IRequest<Result<string>>;

            public sealed class EchoHandler : IRequestHandler<Echo, Result<string>>
            {
                public ValueTask<Result<string>> Handle(Echo request, CancellationToken cancellationToken)
                    => new(Result<string>.Success("handled:" + request.Value));
            }

            public sealed class MarkerBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
                where TRequest : IRequest<TResponse>
            {
                public ValueTask<TResponse> Handle(TRequest request, RequestHandlerDelegate<TRequest, TResponse> next, CancellationToken cancellationToken)
                {
                    Hook.Calls++;
                    return next(request, cancellationToken);
                }
            }

            public static class Hook
            {
                public static int Calls;
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);

        var result = await mediator.Send(mediator.CreateRequest<Result<string>>("Sample.Echo", "x"), TestContext.Current.CancellationToken);

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be("handled:x");
        mediator.ReadStaticField("Sample.Hook", "Calls").Should().Be(1);
    }

    /// <summary>
    /// GIVEN a closed behavior that returns a failure without calling next
    /// WHEN the request is sent
    /// THEN the handler never runs and the behavior's failure is returned.
    /// </summary>
    [Fact]
    public async Task Send_WhenBehaviorShortCircuits_ShouldSkipHandler()
    {
        const string Source = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Blocked(int Id) : IRequest<Result<int>>;

            public sealed class BlockedHandler : IRequestHandler<Blocked, Result<int>>
            {
                public ValueTask<Result<int>> Handle(Blocked request, CancellationToken cancellationToken)
                    => throw new InvalidOperationException("handler must not run");
            }

            public sealed class BlockBehavior : IPipelineBehavior<Blocked, Result<int>>
            {
                public ValueTask<Result<int>> Handle(Blocked request, RequestHandlerDelegate<Blocked, Result<int>> next, CancellationToken cancellationToken)
                    => new(Result<int>.Failure(Error.Failure("BLOCKED", "blocked")));
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);

        var result = await mediator.Send(mediator.CreateRequest<Result<int>>("Sample.Blocked", 7), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("BLOCKED");
    }

    /// <summary>
    /// GIVEN two closed behaviors with different orders
    /// WHEN the request is sent
    /// THEN the lower order runs outermost first and the higher runs innermost.
    /// </summary>
    [Fact]
    public async Task Send_WithOrderedBehaviors_ShouldRunLowerOrderOutermost()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Ping : IRequest<Result<string>>;

            public sealed class PingHandler : IRequestHandler<Ping, Result<string>>
            {
                public ValueTask<Result<string>> Handle(Ping request, CancellationToken cancellationToken)
                    => new(Result<string>.Success("H"));
            }

            [PipelineBehavior(0)]
            public sealed class OuterBehavior : IPipelineBehavior<Ping, Result<string>>
            {
                public async ValueTask<Result<string>> Handle(Ping request, RequestHandlerDelegate<Ping, Result<string>> next, CancellationToken cancellationToken)
                {
                    var response = await next(request, cancellationToken);
                    return response.TryGetValue(out var value) ? Result<string>.Success(value + ">outer") : response;
                }
            }

            [PipelineBehavior(1)]
            public sealed class InnerBehavior : IPipelineBehavior<Ping, Result<string>>
            {
                public async ValueTask<Result<string>> Handle(Ping request, RequestHandlerDelegate<Ping, Result<string>> next, CancellationToken cancellationToken)
                {
                    var response = await next(request, cancellationToken);
                    return response.TryGetValue(out var value) ? Result<string>.Success(value + ">inner") : response;
                }
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);

        var result = await mediator.Send(mediator.CreateRequest<Result<string>>("Sample.Ping"), TestContext.Current.CancellationToken);

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be("H>inner>outer");
    }

    /// <summary>
    /// GIVEN two behaviors with the same order
    /// WHEN the request is sent
    /// THEN ties break by full type name ordinal, so Alpha wraps Beta.
    /// </summary>
    [Fact]
    public async Task Send_WithTiedOrders_ShouldBreakByFullTypeName()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Tie : IRequest<Result<string>>;

            public sealed class TieHandler : IRequestHandler<Tie, Result<string>>
            {
                public ValueTask<Result<string>> Handle(Tie request, CancellationToken cancellationToken)
                    => new(Result<string>.Success("H"));
            }

            public sealed class AlphaBehavior : IPipelineBehavior<Tie, Result<string>>
            {
                public async ValueTask<Result<string>> Handle(Tie request, RequestHandlerDelegate<Tie, Result<string>> next, CancellationToken cancellationToken)
                {
                    var response = await next(request, cancellationToken);
                    return response.TryGetValue(out var value) ? Result<string>.Success(value + ">alpha") : response;
                }
            }

            public sealed class BetaBehavior : IPipelineBehavior<Tie, Result<string>>
            {
                public async ValueTask<Result<string>> Handle(Tie request, RequestHandlerDelegate<Tie, Result<string>> next, CancellationToken cancellationToken)
                {
                    var response = await next(request, cancellationToken);
                    return response.TryGetValue(out var value) ? Result<string>.Success(value + ">beta") : response;
                }
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);

        var result = await mediator.Send(mediator.CreateRequest<Result<string>>("Sample.Tie"), TestContext.Current.CancellationToken);

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be("H>beta>alpha");
    }

    /// <summary>
    /// GIVEN a handler that observes the token
    /// WHEN the request is sent with a live token and then with a cancelled token
    /// THEN the live token reaches the handler and cancellation propagates unchanged.
    /// </summary>
    [Fact]
    public async Task Send_ShouldPassTheTokenAndPropagateCancellation()
    {
        const string Source = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Work : IRequest<Result<string>>;

            public sealed class WorkHandler : IRequestHandler<Work, Result<string>>
            {
                public ValueTask<Result<string>> Handle(Work request, CancellationToken cancellationToken)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        throw new OperationCanceledException(cancellationToken);
                    }

                    return new(Result<string>.Success(cancellationToken.CanBeCanceled ? "token" : "no-token"));
                }
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);
        var request = mediator.CreateRequest<Result<string>>("Sample.Work");
        using var live = new CancellationTokenSource();

        var result = await mediator.Send(request, live.Token);

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be("token");

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Func<Task> act = async () => await mediator.Send(request, cancelled.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>
    /// GIVEN a handler that returns a failure
    /// WHEN the request passes through an open generic behavior
    /// THEN the failure flows through untouched.
    /// </summary>
    [Fact]
    public async Task Send_ShouldKeepAFailureResultUntouched()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Missing(int Id) : IRequest<Result<string>>;

            public sealed class MissingHandler : IRequestHandler<Missing, Result<string>>
            {
                public ValueTask<Result<string>> Handle(Missing request, CancellationToken cancellationToken)
                    => new(Result<string>.Failure(Error.NotFound("MISSING", "not found")));
            }

            public sealed class PassThroughBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
                where TRequest : IRequest<TResponse>
            {
                public ValueTask<TResponse> Handle(TRequest request, RequestHandlerDelegate<TRequest, TResponse> next, CancellationToken cancellationToken)
                    => next(request, cancellationToken);
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);

        var result = await mediator.Send(mediator.CreateRequest<Result<string>>("Sample.Missing", 9), TestContext.Current.CancellationToken);

        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("MISSING");
        error.Type.Should().Be(ErrorType.NotFound);
    }

    /// <summary>
    /// GIVEN an open generic behavior constrained to value-type responses
    /// WHEN the request's response satisfies the constraint
    /// THEN the behavior closes, compiles and runs.
    /// </summary>
    [Fact]
    public async Task Send_WithConstrainedOpenBehavior_ShouldCloseAndRun()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Counted : IRequest<Result<int>>;

            public sealed class CountedHandler : IRequestHandler<Counted, Result<int>>
            {
                public ValueTask<Result<int>> Handle(Counted request, CancellationToken cancellationToken)
                    => new(Result<int>.Success(42));
            }

            public sealed class StructOnlyBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
                where TRequest : IRequest<TResponse>
                where TResponse : struct
            {
                public ValueTask<TResponse> Handle(TRequest request, RequestHandlerDelegate<TRequest, TResponse> next, CancellationToken cancellationToken)
                {
                    Hook.Calls++;
                    return next(request, cancellationToken);
                }
            }

            public static class Hook
            {
                public static int Calls;
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);

        var result = await mediator.Send(mediator.CreateRequest<Result<int>>("Sample.Counted"), TestContext.Current.CancellationToken);

        result.GetValueOrDefault().Should().Be(42);
        mediator.ReadStaticField("Sample.Hook", "Calls").Should().Be(1);
    }

    /// <summary>
    /// GIVEN a compilation with one handler and one behavior
    /// WHEN the generator emits the dispatcher
    /// THEN the generated source uses no reflection, no runtime generic construction and no
    /// assembly scanning.
    /// </summary>
    [Fact]
    public void GeneratedSource_ShouldUseNoReflection()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Simple : IRequest<Result<int>>;

            public sealed class SimpleHandler : IRequestHandler<Simple, Result<int>>
            {
                public ValueTask<Result<int>> Handle(Simple request, CancellationToken cancellationToken)
                    => new(Result<int>.Success(1));
            }

            public sealed class SimpleBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
                where TRequest : IRequest<TResponse>
            {
                public ValueTask<TResponse> Handle(TRequest request, RequestHandlerDelegate<TRequest, TResponse> next, CancellationToken cancellationToken)
                    => next(request, cancellationToken);
            }
            """;

        var run = MediatorHarness.Run(Source);

        run.Sources.Should().NotBeEmpty();
        var banned = new[]
        {
            "System.Reflection",
            "MakeGenericType",
            "Activator",
            "GetType(",
            "typeof(",
            "Assembly.Load",
            "Assembly.Get",
            "GetTypes(",
            "GetMethods",
            "GetConstructors",
            "InvokeMember",
            "DynamicInvoke",
        };
        foreach (var token in banned)
        {
            run.Text.Should().NotContain(token, $"the generated dispatcher must not use '{token}'");
        }
    }
}
