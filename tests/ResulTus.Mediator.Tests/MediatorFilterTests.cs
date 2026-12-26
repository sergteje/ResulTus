// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator.Tests;

/// <summary>Compile-time eligibility rules for behavior and decorator pipelines.</summary>
public class MediatorFilterTests
{
    private const string Source = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus.Mediator;

        namespace FilterSample;
        public interface ICommand { }
        [AttributeUsage(AttributeTargets.Class)]
        public sealed class SkipAuditAttribute : Attribute { }

        public sealed record Command : IRequest<string>, ICommand;
        public sealed record Query : IRequest<string>;
        [SkipAudit]
        public sealed record InternalCommand : IRequest<string>, ICommand;
        public sealed record Explicit : IRequest<string>;
        public sealed record CommandHandlerMessage : IRequest<int>, ICommand;

        public sealed class CommandHandler : IRequestHandler<Command, string>
        {
            public ValueTask<string> Handle(Command request, CancellationToken token) => new("H");
        }
        public sealed class QueryHandler : IRequestHandler<Query, string>
        {
            public ValueTask<string> Handle(Query request, CancellationToken token) => new("H");
        }
        public sealed class InternalHandler : IRequestHandler<InternalCommand, string>
        {
            public ValueTask<string> Handle(InternalCommand request, CancellationToken token) => new("H");
        }
        public sealed class ExplicitHandler : IRequestHandler<Explicit, string>
        {
            public ValueTask<string> Handle(Explicit request, CancellationToken token) => new("H");
        }
        public sealed class IntHandler : IRequestHandler<CommandHandlerMessage, int>
        {
            public ValueTask<int> Handle(CommandHandlerMessage request, CancellationToken token) => new(42);
        }

        [PipelineBehavior(-10)]
        [PipelineFilter(typeof(ICommand))]
        [PipelineFilter(typeof(Explicit))]
        [PipelineFilter(typeof(SkipAuditAttribute), false)]
        public sealed class Audit<TRequest> : IPipelineBehavior<TRequest, string>
            where TRequest : IRequest<string>
        {
            public Audit()
            {
                if (typeof(TRequest) != typeof(Command) && typeof(TRequest) != typeof(Explicit))
                    throw new InvalidOperationException("excluded behavior constructed");
            }
            public async ValueTask<string> Handle(TRequest request, RequestHandlerDelegate<TRequest, string> next, CancellationToken token)
                => "A(" + await next(request, token) + ")";
        }

        [PipelineFilter(typeof(ICommand), false)]
        public sealed class QueryOnly<TRequest> : IPipelineBehavior<TRequest, string>
            where TRequest : IRequest<string>
        {
            public async ValueTask<string> Handle(TRequest request, RequestHandlerDelegate<TRequest, string> next, CancellationToken token)
                => "Q(" + await next(request, token) + ")";
        }

        [HandlerDecorator]
        [PipelineFilter(typeof(Command))]
        public sealed class CommandDecorator<TRequest> : IHandlerDecorator<TRequest, string>
            where TRequest : IRequest<string>
        {
            public async ValueTask<string> Handle(TRequest request, RequestHandlerDelegate<TRequest, string> next, CancellationToken token)
                => "D(" + await next(request, token) + ")";
        }
        """;

    /// <summary>Inclusions are alternatives, exclusions win, constraints and response templates still apply.</summary>
    [Fact]
    public async Task Selection_ShouldRespectMarkersResponsesAndOrder()
    {
        var run = MediatorHarness.Run(Source);
        run.Diagnostics.Should().BeEmpty();
        var mediator = new DynamicMediator(run.Emit());
        var token = TestContext.Current.CancellationToken;

        (await mediator.Send(mediator.CreateRequest<string>("FilterSample.Command"), token)).Should().Be("A(D(H))");
        (await mediator.Send(mediator.CreateRequest<string>("FilterSample.Query"), token)).Should().Be("Q(H)");
        (await mediator.Send(mediator.CreateRequest<string>("FilterSample.InternalCommand"), token)).Should().Be("H");
        (await mediator.Send(mediator.CreateRequest<string>("FilterSample.Explicit"), token)).Should().Be("A(Q(H))");
        (await mediator.Send(mediator.CreateRequest<int>("FilterSample.CommandHandlerMessage"), token)).Should().Be(42);
        run.Text.Should().NotContain("Audit<global::FilterSample.Query>");
        run.Text.Should().NotContain("Audit<global::FilterSample.InternalCommand>");
        run.Text.Should().NotContain("Audit<global::FilterSample.CommandHandlerMessage>");
        run.Text.Should().NotContain("CommandDecorator<global::FilterSample.Query>");
    }

    /// <summary>A closed behavior annotated for another request is not instantiated or registered.</summary>
    [Fact]
    public void ClosedBehavior_ShouldBeOmitted()
    {
        var run = MediatorHarness.Run("""
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus.Mediator;
            namespace ClosedFilters;
            public sealed record Ping : IRequest<int>;
            public sealed record Other;
            public sealed class Handler : IRequestHandler<Ping, int>
            {
                public ValueTask<int> Handle(Ping request, CancellationToken token) => new(1);
            }
            [PipelineFilter(typeof(Other))]
            public sealed class Excluded : IPipelineBehavior<Ping, int>
            {
                public ValueTask<int> Handle(Ping request, RequestHandlerDelegate<Ping, int> next, CancellationToken token)
                    => next(request, token);
            }
            """);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.Text.Should().NotContain("global::ClosedFilters.Excluded");
    }

    /// <summary>Contradictory markers and unsupported marker shapes report a compile-time error.</summary>
    [Theory]
    [InlineData("[PipelineFilter(typeof(Ping))] [PipelineFilter(typeof(Ping), false)]")]
    [InlineData("[PipelineFilter(typeof(System.Collections.Generic.List<>))]")]
    [InlineData("[PipelineFilter(null)]")]
    public void InvalidFilters_ShouldBeDiagnosed(string attributes)
    {
        var run = MediatorHarness.Run("""
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus.Mediator;
            namespace InvalidFilters;
            public sealed record Ping : IRequest<int>;
            public sealed class Handler : IRequestHandler<Ping, int>
            {
                public ValueTask<int> Handle(Ping request, CancellationToken token) => new(1);
            }
            """ + attributes + """
            public sealed class Filtered : IPipelineBehavior<Ping, int>
            {
                public ValueTask<int> Handle(Ping request, RequestHandlerDelegate<Ping, int> next, CancellationToken token)
                    => next(request, token);
            }
            """);

        run.Diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "RESULTMED007");
        run.Text.Should().NotContain("global::InvalidFilters.Filtered");
    }

    /// <summary>Filtering uses marker identity from metadata and does not rely on runtime discovery.</summary>
    [Fact]
    public async Task ReferencedBehavior_ShouldSelectOnlyMatchingRequests()
    {
        const string Library = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus.Mediator;
            namespace FilterLibrary;
            public interface ICommand { }
            [PipelineFilter(typeof(ICommand))]
            public sealed class Selected<TRequest> : IPipelineBehavior<TRequest, int>
                where TRequest : IRequest<int>
            {
                public async ValueTask<int> Handle(TRequest request, RequestHandlerDelegate<TRequest, int> next, CancellationToken token)
                    => 10 + await next(request, token);
            }
            """;
        const string Application = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus.Mediator;
            namespace FilterApplication;
            public sealed record Command : IRequest<int>, FilterLibrary.ICommand;
            public sealed record Query : IRequest<int>;
            public sealed class CommandHandler : IRequestHandler<Command, int>
            {
                public ValueTask<int> Handle(Command request, CancellationToken token) => new(1);
            }
            public sealed class QueryHandler : IRequestHandler<Query, int>
            {
                public ValueTask<int> Handle(Query request, CancellationToken token) => new(1);
            }
            """;
        var image = MediatorHarness.EmitLibrary("MediatorFilterLibrary", Library);
        MediatorHarness.LoadDynamic("MediatorFilterLibrary", image);
        var run = MediatorHarness.Run(Application, ("MediatorFilterLibrary", image));
        run.Diagnostics.Should().BeEmpty();
        var mediator = new DynamicMediator(run.Emit());
        var token = TestContext.Current.CancellationToken;

        (await mediator.Send(mediator.CreateRequest<int>("FilterApplication.Command"), token)).Should().Be(11);
        (await mediator.Send(mediator.CreateRequest<int>("FilterApplication.Query"), token)).Should().Be(1);
        run.Text.Should().NotContain("Selected<global::FilterApplication.Query>");
        run.Text.Should().NotContain("typeof(");
    }
    /// <summary>A selected behavior can short-circuit a request; excluded requests retain cancellation flow.</summary>
    [Fact]
    public async Task SelectedBehavior_ShouldShortCircuitAndExcludedRequestShouldPropagateCancellation()
    {
        const string Code = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;
            namespace FilterControl;
            public sealed record Block : IRequest<Result<int>>;
            public sealed record Pass : IRequest<Result<int>>;
            public sealed class BlockHandler : IRequestHandler<Block, Result<int>>
            {
                public ValueTask<Result<int>> Handle(Block request, CancellationToken token)
                    => throw new InvalidOperationException("short circuit failed");
            }
            public sealed class PassHandler : IRequestHandler<Pass, Result<int>>
            {
                public ValueTask<Result<int>> Handle(Pass request, CancellationToken token)
                {
                    token.ThrowIfCancellationRequested();
                    return new(Result<int>.Success(1));
                }
            }
            [PipelineFilter(typeof(Block))]
            public sealed class Guard<TRequest> : IPipelineBehavior<TRequest, Result<int>>
                where TRequest : IRequest<Result<int>>
            {
                public ValueTask<Result<int>> Handle(TRequest request, RequestHandlerDelegate<TRequest, Result<int>> next, CancellationToken token)
                    => new(Result<int>.Failure(Error.Validation("BLOCK", "blocked")));
            }
            """;
        var run = MediatorHarness.Run(Code);
        run.Diagnostics.Should().BeEmpty();
        var mediator = new DynamicMediator(run.Emit());
        var result = await mediator.Send(mediator.CreateRequest<Result<int>>("FilterControl.Block"), TestContext.Current.CancellationToken);
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("BLOCK");

        using var source = new CancellationTokenSource();
        source.Cancel();
        Func<Task> cancelled = async () => await mediator.Send(
            mediator.CreateRequest<Result<int>>("FilterControl.Pass"), source.Token);
        await cancelled.Should().ThrowAsync<OperationCanceledException>();
    }

}
