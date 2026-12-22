// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator.Tests;

/// <summary>
/// Tests for the generator's compile-time diagnostics: a request without a handler and a request
/// with more than one handler are errors, not runtime surprises.
/// </summary>
public class MediatorDiagnosticTests
{
    /// <summary>
    /// GIVEN a request type with no handler
    /// WHEN the generator runs
    /// THEN it reports <c>RESULTMED001</c> naming the request and emits no dispatcher.
    /// </summary>
    [Fact]
    public void RequestWithoutHandler_ShouldReportResultMed001()
    {
        const string Source = """
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Orphan : IRequest<Result<string>>;
            """;

        var run = MediatorHarness.Run(Source);

        var diagnostic = run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMED001").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("Sample.Orphan");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN two handlers for the same request
    /// WHEN the generator runs
    /// THEN it reports <c>RESULTMED002</c> naming the request and both handlers, and emits no
    /// dispatcher for the broken pair.
    /// </summary>
    [Fact]
    public void DuplicateHandlers_ShouldReportResultMed002()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Ambiguous : IRequest<Result<int>>;

            public sealed class HandlerA : IRequestHandler<Ambiguous, Result<int>>
            {
                public ValueTask<Result<int>> Handle(Ambiguous request, CancellationToken cancellationToken)
                    => new(Result<int>.Success(1));
            }

            public sealed class HandlerB : IRequestHandler<Ambiguous, Result<int>>
            {
                public ValueTask<Result<int>> Handle(Ambiguous request, CancellationToken cancellationToken)
                    => new(Result<int>.Success(2));
            }
            """;

        var run = MediatorHarness.Run(Source);

        var diagnostic = run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMED002").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        var message = diagnostic.GetMessage();
        message.Should().Contain("Sample.Ambiguous");
        message.Should().Contain("Sample.HandlerA");
        message.Should().Contain("Sample.HandlerB");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN a generic handler, a generic behavior with a type parameter unused by its response
    /// template, a nested generic behavior, a response template that references the request type
    /// parameter and a behavior whose first interface argument is not its first type parameter
    /// WHEN the generator runs
    /// THEN all are reported as <c>RESULTMED003</c> instead of being silently skipped.
    /// </summary>
    [Fact]
    public void UnsupportedShapes_ShouldReportResultMed003()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record GenericRequest : IRequest<Result<int>>;

            public sealed class ValidHandler : IRequestHandler<GenericRequest, Result<int>>
            {
                public ValueTask<Result<int>> Handle(GenericRequest request, CancellationToken cancellationToken)
                    => new(Result<int>.Success(1));
            }

            public sealed class GenericHandler<T> : IRequestHandler<GenericRequest, Result<T>>
            {
                public ValueTask<Result<T>> Handle(GenericRequest request, CancellationToken cancellationToken)
                    => throw new System.NotImplementedException();
            }

            public sealed class UnboundBehavior<TRequest, TUnused> : IPipelineBehavior<TRequest, Result<int>>
                where TRequest : IRequest<Result<int>>
            {
                public ValueTask<Result<int>> Handle(TRequest request, RequestHandlerDelegate<TRequest, Result<int>> next, CancellationToken cancellationToken)
                    => next(request, cancellationToken);
            }

            public static class Container<T>
            {
                public sealed class NestedBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
                    where TRequest : IRequest<TResponse>
                {
                    public ValueTask<TResponse> Handle(TRequest request, RequestHandlerDelegate<TRequest, TResponse> next, CancellationToken cancellationToken)
                        => next(request, cancellationToken);
                }
            }

            public sealed class RequestInResponseBehavior<TRequest> : IPipelineBehavior<TRequest, Result<TRequest>>
                where TRequest : IRequest<Result<TRequest>>
            {
                public ValueTask<Result<TRequest>> Handle(TRequest request, RequestHandlerDelegate<TRequest, Result<TRequest>> next, CancellationToken cancellationToken)
                    => next(request, cancellationToken);
            }

            public sealed class SwappedBehavior<TFirst, TSecond> : IPipelineBehavior<TSecond, Result<TFirst, string>>
                where TSecond : IRequest<Result<TFirst, string>>
            {
                public ValueTask<Result<TFirst, string>> Handle(TSecond request, RequestHandlerDelegate<TSecond, Result<TFirst, string>> next, CancellationToken cancellationToken)
                    => next(request, cancellationToken);
            }
            """;

        var run = MediatorHarness.Run(Source);

        var diagnostics = run.Diagnostics.Where(d => d.Id == "RESULTMED003").ToArray();
        diagnostics.Should().HaveCount(5);
        diagnostics.Select(d => d.GetMessage()).Should().Contain(message => message.Contains("GenericHandler"));
        diagnostics.Select(d => d.GetMessage()).Should().Contain(message => message.Contains("UnboundBehavior"));
        diagnostics.Select(d => d.GetMessage()).Should().Contain(message => message.Contains("NestedBehavior"));
        diagnostics.Select(d => d.GetMessage()).Should().Contain(message => message.Contains("RequestInResponseBehavior"));
        diagnostics.Select(d => d.GetMessage()).Should().Contain(message => message.Contains("SwappedBehavior"));
    }
}
