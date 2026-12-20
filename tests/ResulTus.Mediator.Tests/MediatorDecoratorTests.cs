// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator.Tests;

/// <summary>Decorator contract: an attributed decorator wraps the handler call.</summary>
public class MediatorDecoratorTests
{
    private const string Source = """
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus;
        using ResulTus.Mediator;

        namespace Sample;

        public sealed record DecoratedRequest(int Value) : IRequest<Result<int>>;

        public sealed class DecoratedRequestHandler : IRequestHandler<DecoratedRequest, Result<int>>
        {
            public ValueTask<Result<int>> Handle(DecoratedRequest request, CancellationToken cancellationToken)
                => new(Result<int>.Success(request.Value));
        }

        [HandlerDecorator(0)]
        public sealed class DoublingDecorator : IHandlerDecorator<DecoratedRequest, Result<int>>
        {
            public async ValueTask<Result<int>> Handle(
                DecoratedRequest request,
                RequestHandlerDelegate<DecoratedRequest, Result<int>> next,
                CancellationToken cancellationToken)
            {
                var response = await next(request, cancellationToken);
                return response.TryGetValue(out var value) ? Result<int>.Success(value * 2) : response;
            }
        }
        """;

    /// <summary>
    /// GIVEN a handler with a decorated request
    /// WHEN the request is dispatched
    /// THEN the decorator wraps the handler and doubles its response.
    /// </summary>
    [Fact]
    public async Task Send_WithDecorator_ShouldWrapTheHandler()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var mediator = new DynamicMediator(assembly);
        var result = await mediator.Send(
            mediator.CreateRequest<Result<int>>("Sample.DecoratedRequest", 21),
            TestContext.Current.CancellationToken);

        result.GetValueOrDefault().Should().Be(42);
    }
}
