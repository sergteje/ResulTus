// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator.Tests;

/// <summary>Ambiguous pipeline components must never silently omit one request pair.</summary>
public class MediatorMultiInterfaceTests
{
    /// <summary>GIVEN two request pairs on one component, the compiler reports a blocking error.</summary>
    [Theory]
    [InlineData("IPipelineBehavior", "[PipelineBehavior(-1000)]", false)]
    [InlineData("IHandlerDecorator", "[HandlerDecorator(-1000)]", false)]
    [InlineData("IPipelineBehavior", "[PipelineBehavior(-1000)]", true)]
    [InlineData("IHandlerDecorator", "[HandlerDecorator(-1000)]", true)]
    public void MultipleRequestPairs_ShouldReportResultMed003(
        string role, string attribute, bool fromReference)
    {
        var source = $$"""
            using ResulTus.Mediator;
            using System.Threading;
            using System.Threading.Tasks;
            namespace Sample;
            public record A : IRequest<int>;
            public record B : IRequest<int>;
            public sealed class HandlerA : IRequestHandler<A, int>
            {
                public ValueTask<int> Handle(A request, CancellationToken token) => new(10);
            }
            public sealed class HandlerB : IRequestHandler<B, int>
            {
                public ValueTask<int> Handle(B request, CancellationToken token) => new(20);
            }

            {{attribute}}
            public sealed class Gate : {{role}}<A, int>, {{role}}<B, int>
            {
                public ValueTask<int> Handle(A request, RequestHandlerDelegate<A, int> next, CancellationToken token)
                    => new(-1);
                public ValueTask<int> Handle(B request, RequestHandlerDelegate<B, int> next, CancellationToken token)
                    => new(-1);
            }
            """;

        var run = fromReference
            ? MediatorHarness.Run("namespace Application; public class Marker { }",
                ("AmbiguousPipelineLibrary", MediatorHarness.EmitLibrary("AmbiguousPipelineLibrary", source)))
            : MediatorHarness.Run(source);

        var diagnostic = run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMED003").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("Sample.Gate").And.Contain("multiple").And.Contain(role);
        // Keep emitting valid handlers, but do not register an arbitrary subset of the component's pairs.
        run.Text.Should().Contain("global::Sample.HandlerA").And.Contain("global::Sample.HandlerB");
        run.Text.Should().NotContain("global::Sample.Gate");
    }
}
