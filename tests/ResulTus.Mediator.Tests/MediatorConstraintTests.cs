// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator.Tests;

/// <summary>
/// Tests for constraint-aware closure: an open generic behavior or decorator whose generic
/// constraints the closed handler does not satisfy is skipped instead of emitted.
/// </summary>
public class MediatorConstraintTests
{
    /// <summary>
    /// GIVEN an open behavior constrained to value-type responses and two handlers, one with a
    /// value-type response and one with a reference-type response
    /// WHEN the generator emits the dispatcher and both requests run
    /// THEN the behavior MUST close only for the value-type response and wrap only that request.
    /// </summary>
    [Fact]
    public async Task Send_BehaviorWithStructConstraint_ShouldSkipReferenceResponseHandler()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record ValueWork : IRequest<Result<int>>;

            public sealed class ValueWorkHandler : IRequestHandler<ValueWork, Result<int>>
            {
                public ValueTask<Result<int>> Handle(ValueWork request, CancellationToken cancellationToken)
                    => new(Result<int>.Success(1));
            }

            public sealed record TextWork : IRequest<string>;

            public sealed class TextWorkHandler : IRequestHandler<TextWork, string>
            {
                public ValueTask<string> Handle(TextWork request, CancellationToken cancellationToken)
                    => new("text");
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

        var run = MediatorHarness.Run(Source);
        var assembly = run.Emit();
        var mediator = new DynamicMediator(assembly);

        var value = await mediator.Send(mediator.CreateRequest<Result<int>>("Sample.ValueWork"), TestContext.Current.CancellationToken);
        value.GetValueOrDefault().Should().Be(1);
        mediator.ReadStaticField("Sample.Hook", "Calls").Should().Be(1);

        var text = await mediator.Send(mediator.CreateRequest<string>("Sample.TextWork"), TestContext.Current.CancellationToken);
        text.Should().Be("text");
        mediator.ReadStaticField("Sample.Hook", "Calls").Should().Be(1);

        run.Text.Should().Contain("StructOnlyBehavior<global::Sample.ValueWork");
        run.Text.Should().NotContain("StructOnlyBehavior<global::Sample.TextWork");
    }

    /// <summary>
    /// GIVEN an open behavior constrained to a marker request interface and two handlers, only one
    /// of whose request types implements it
    /// WHEN the generator emits the dispatcher and both requests run
    /// THEN the behavior MUST close only for the marked request.
    /// </summary>
    [Fact]
    public async Task Send_BehaviorWithInterfaceConstraint_ShouldSkipUnmarkedHandler()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public interface IMarkedRequest : IRequest<Result<int>>;

            public sealed record MarkedWork : IMarkedRequest;

            public sealed class MarkedWorkHandler : IRequestHandler<MarkedWork, Result<int>>
            {
                public ValueTask<Result<int>> Handle(MarkedWork request, CancellationToken cancellationToken)
                    => new(Result<int>.Success(2));
            }

            public sealed record PlainWork : IRequest<Result<int>>;

            public sealed class PlainWorkHandler : IRequestHandler<PlainWork, Result<int>>
            {
                public ValueTask<Result<int>> Handle(PlainWork request, CancellationToken cancellationToken)
                    => new(Result<int>.Success(3));
            }

            public sealed class MarkedBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
                where TRequest : IRequest<TResponse>, IMarkedRequest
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

        var run = MediatorHarness.Run(Source);
        var assembly = run.Emit();
        var mediator = new DynamicMediator(assembly);

        var marked = await mediator.Send(mediator.CreateRequest<Result<int>>("Sample.MarkedWork"), TestContext.Current.CancellationToken);
        marked.GetValueOrDefault().Should().Be(2);
        mediator.ReadStaticField("Sample.Hook", "Calls").Should().Be(1);

        var plain = await mediator.Send(mediator.CreateRequest<Result<int>>("Sample.PlainWork"), TestContext.Current.CancellationToken);
        plain.GetValueOrDefault().Should().Be(3);
        mediator.ReadStaticField("Sample.Hook", "Calls").Should().Be(1);

        run.Text.Should().Contain("MarkedBehavior<global::Sample.MarkedWork");
        run.Text.Should().NotContain("MarkedBehavior<global::Sample.PlainWork");
    }

    /// <summary>
    /// GIVEN an open decorator constrained to reference-type responses and two handlers
    /// WHEN the generator emits the dispatcher and both requests run
    /// THEN the decorator MUST wrap only the reference-type response.
    /// </summary>
    [Fact]
    public async Task Send_DecoratorWithClassConstraint_ShouldSkipStructResponseHandler()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record TextWork : IRequest<string>;

            public sealed class TextWorkHandler : IRequestHandler<TextWork, string>
            {
                public ValueTask<string> Handle(TextWork request, CancellationToken cancellationToken)
                    => new("ok");
            }

            public sealed record ValueWork : IRequest<Result<int>>;

            public sealed class ValueWorkHandler : IRequestHandler<ValueWork, Result<int>>
            {
                public ValueTask<Result<int>> Handle(ValueWork request, CancellationToken cancellationToken)
                    => new(Result<int>.Success(5));
            }

            [HandlerDecorator(0)]
            public sealed class ClassOnlyDecorator<TRequest, TResponse> : IHandlerDecorator<TRequest, TResponse>
                where TRequest : IRequest<TResponse>
                where TResponse : class
            {
                public async ValueTask<TResponse> Handle(
                    TRequest request,
                    RequestHandlerDelegate<TRequest, TResponse> next,
                    CancellationToken cancellationToken)
                {
                    var response = await next(request, cancellationToken);
                    return response is string text ? (TResponse)(object)(text + "!") : response;
                }
            }
            """;

        var run = MediatorHarness.Run(Source);
        var assembly = run.Emit();
        var mediator = new DynamicMediator(assembly);

        var text = await mediator.Send(mediator.CreateRequest<string>("Sample.TextWork"), TestContext.Current.CancellationToken);
        text.Should().Be("ok!");

        var value = await mediator.Send(mediator.CreateRequest<Result<int>>("Sample.ValueWork"), TestContext.Current.CancellationToken);
        value.GetValueOrDefault().Should().Be(5);

        run.Text.Should().Contain("ClassOnlyDecorator<global::Sample.TextWork");
        run.Text.Should().NotContain("ClassOnlyDecorator<global::Sample.ValueWork");
    }
}
