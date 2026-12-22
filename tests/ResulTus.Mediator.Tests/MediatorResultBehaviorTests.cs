// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator.Tests;

/// <summary>
/// Behavior and decorator contracts over wrapped responses: a generic component can target the
/// success and error type parameters of a <c>Result</c> response and the generator closes it per
/// matching handler.
/// </summary>
public class MediatorResultBehaviorTests
{
    /// <summary>
    /// GIVEN a generic behavior over a typed result response with a concrete error type
    /// WHEN the request is sent
    /// THEN the behavior closes, short-circuits with the typed failure and the handler never runs.
    /// </summary>
    [Fact]
    public async Task Send_WithTypedResultBehavior_ShouldShortCircuitWithTheTypedError()
    {
        const string Source = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Blocked(int Id) : IRequest<Result<int, string>>;

            public sealed class BlockedHandler : IRequestHandler<Blocked, Result<int, string>>
            {
                public ValueTask<Result<int, string>> Handle(Blocked request, CancellationToken cancellationToken)
                    => throw new InvalidOperationException("handler must not run");
            }

            public sealed class GuardBehavior<TRequest, TSuccess> : IPipelineBehavior<TRequest, Result<TSuccess, string>>
                where TRequest : IRequest<Result<TSuccess, string>>
            {
                public ValueTask<Result<TSuccess, string>> Handle(
                    TRequest request,
                    RequestHandlerDelegate<TRequest, Result<TSuccess, string>> next,
                    CancellationToken cancellationToken)
                    => new(Result<TSuccess, string>.Failure("BLOCKED"));
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);

        var result = await mediator.Send(
            mediator.CreateRequest<Result<int, string>>("Sample.Blocked", 7),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error.Should().Be("BLOCKED");
    }

    /// <summary>
    /// GIVEN one generic behavior over a wrapped typed result and two requests with different
    /// success and error types
    /// WHEN both requests are sent
    /// THEN the behavior closes once per request with its concrete type arguments.
    /// </summary>
    [Fact]
    public async Task Send_WithGenericTypedResultBehavior_ShouldClosePerRequest()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record First : IRequest<Result<int, string>>;

            public sealed class FirstHandler : IRequestHandler<First, Result<int, string>>
            {
                public ValueTask<Result<int, string>> Handle(First request, CancellationToken cancellationToken)
                    => new(Result<int, string>.Success(1));
            }

            public sealed record Second : IRequest<Result<string, int>>;

            public sealed class SecondHandler : IRequestHandler<Second, Result<string, int>>
            {
                public ValueTask<Result<string, int>> Handle(Second request, CancellationToken cancellationToken)
                    => new(Result<string, int>.Success("two"));
            }

            public sealed class ObserveBehavior<TRequest, TSuccess, TError>
                : IPipelineBehavior<TRequest, Result<TSuccess, TError>>
                where TRequest : IRequest<Result<TSuccess, TError>>
            {
                public ValueTask<Result<TSuccess, TError>> Handle(
                    TRequest request,
                    RequestHandlerDelegate<TRequest, Result<TSuccess, TError>> next,
                    CancellationToken cancellationToken)
                {
                    Hook.Closed += typeof(TRequest).Name + "|" + typeof(TSuccess).Name + "|" + typeof(TError).Name + ";";
                    return next(request, cancellationToken);
                }
            }

            public static class Hook
            {
                public static string Closed = string.Empty;
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);

        var first = await mediator.Send(
            mediator.CreateRequest<Result<int, string>>("Sample.First"),
            TestContext.Current.CancellationToken);
        var second = await mediator.Send(
            mediator.CreateRequest<Result<string, int>>("Sample.Second"),
            TestContext.Current.CancellationToken);

        first.TryGetValue(out var firstValue).Should().BeTrue();
        second.TryGetValue(out var secondValue).Should().BeTrue();
        firstValue.Should().Be(1);
        secondValue.Should().Be("two");
        mediator.ReadStaticField("Sample.Hook", "Closed").Should()
            .Be("First|Int32|String;Second|String|Int32;");
    }

    /// <summary>
    /// GIVEN a behavior targeting the single-error <c>Result&lt;TSuccess&gt;</c> shape and one
    /// handler returning that shape plus one returning a typed result
    /// WHEN both requests are sent
    /// THEN the behavior applies only to the matching response shape and closes with its success type.
    /// </summary>
    [Fact]
    public async Task Send_WithSingleErrorResultWrapper_ShouldApplyOnlyToMatchingResponses()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Simple(int Id) : IRequest<Result<int>>;

            public sealed class SimpleHandler : IRequestHandler<Simple, Result<int>>
            {
                public ValueTask<Result<int>> Handle(Simple request, CancellationToken cancellationToken)
                    => throw new System.InvalidOperationException("handler must not run");
            }

            public sealed record Typed(int Id) : IRequest<Result<int, string>>;

            public sealed class TypedHandler : IRequestHandler<Typed, Result<int, string>>
            {
                public ValueTask<Result<int, string>> Handle(Typed request, CancellationToken cancellationToken)
                    => new(Result<int, string>.Success(9));
            }

            public sealed class ShortCircuitBehavior<TRequest, TSuccess>
                : IPipelineBehavior<TRequest, Result<TSuccess>>
                where TRequest : IRequest<Result<TSuccess>>
            {
                public ValueTask<Result<TSuccess>> Handle(
                    TRequest request,
                    RequestHandlerDelegate<TRequest, Result<TSuccess>> next,
                    CancellationToken cancellationToken)
                {
                    Hook.Calls++;
                    return new(Result<TSuccess>.Failure(Error.Failure("SHORT", "stop")));
                }
            }

            public static class Hook
            {
                public static int Calls;
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);

        var simple = await mediator.Send(
            mediator.CreateRequest<Result<int>>("Sample.Simple", 1),
            TestContext.Current.CancellationToken);
        var typed = await mediator.Send(
            mediator.CreateRequest<Result<int, string>>("Sample.Typed", 2),
            TestContext.Current.CancellationToken);

        simple.IsFailure.Should().BeTrue();
        simple.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("SHORT");
        typed.TryGetValue(out var typedValue).Should().BeTrue();
        typedValue.Should().Be(9);
        mediator.ReadStaticField("Sample.Hook", "Calls").Should().Be(1);
    }

    /// <summary>
    /// GIVEN an open generic decorator over a typed result response
    /// WHEN the request is sent
    /// THEN the decorator closes with the response's success and error types and wraps the handler.
    /// </summary>
    [Fact]
    public async Task Send_WithTypedResultDecorator_ShouldCloseWithTheResponseTypeArguments()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Decorated(int Value) : IRequest<Result<int, string>>;

            public sealed class DecoratedHandler : IRequestHandler<Decorated, Result<int, string>>
            {
                public ValueTask<Result<int, string>> Handle(Decorated request, CancellationToken cancellationToken)
                    => new(Result<int, string>.Success(request.Value));
            }

            [HandlerDecorator(0)]
            public sealed class TrackingDecorator<TRequest, TSuccess, TError>
                : IHandlerDecorator<TRequest, Result<TSuccess, TError>>
                where TRequest : IRequest<Result<TSuccess, TError>>
            {
                public ValueTask<Result<TSuccess, TError>> Handle(
                    TRequest request,
                    RequestHandlerDelegate<TRequest, Result<TSuccess, TError>> next,
                    CancellationToken cancellationToken)
                {
                    Hook.Closed = typeof(TRequest).Name + "|" + typeof(TSuccess).Name + "|" + typeof(TError).Name;
                    return next(request, cancellationToken);
                }
            }

            public static class Hook
            {
                public static string Closed = string.Empty;
            }
            """;

        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);

        var result = await mediator.Send(
            mediator.CreateRequest<Result<int, string>>("Sample.Decorated", 21),
            TestContext.Current.CancellationToken);

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(21);
        mediator.ReadStaticField("Sample.Hook", "Closed").Should().Be("Decorated|Int32|String");
    }

    /// <summary>
    /// GIVEN a wrapped response behavior constrained to a value-type success
    /// WHEN the request's success type satisfies the constraint
    /// THEN the behavior closes, compiles and runs.
    /// </summary>
    [Fact]
    public async Task Send_WithConstrainedTypedResultBehavior_ShouldCloseAndRun()
    {
        const string Source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus;
            using ResulTus.Mediator;

            namespace Sample;

            public sealed record Counted : IRequest<Result<int, string>>;

            public sealed class CountedHandler : IRequestHandler<Counted, Result<int, string>>
            {
                public ValueTask<Result<int, string>> Handle(Counted request, CancellationToken cancellationToken)
                    => new(Result<int, string>.Success(42));
            }

            public sealed class StructOnlyBehavior<TRequest, TSuccess>
                : IPipelineBehavior<TRequest, Result<TSuccess, string>>
                where TRequest : IRequest<Result<TSuccess, string>>
                where TSuccess : struct
            {
                public ValueTask<Result<TSuccess, string>> Handle(
                    TRequest request,
                    RequestHandlerDelegate<TRequest, Result<TSuccess, string>> next,
                    CancellationToken cancellationToken)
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

        var result = await mediator.Send(
            mediator.CreateRequest<Result<int, string>>("Sample.Counted"),
            TestContext.Current.CancellationToken);

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(42);
        mediator.ReadStaticField("Sample.Hook", "Calls").Should().Be(1);
    }
}
