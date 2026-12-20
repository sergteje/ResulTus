// Copyright (c) ResulTus. All rights reserved.

using System.Reflection;

namespace ResulTus.Mediator.Tests;

/// <summary>
/// Multi-assembly aggregation: a composition root discovers public handlers and behaviors from
/// referenced assemblies through Roslyn metadata symbols and emits one dispatcher for all of them.
/// </summary>
public class MediatorMultiAssemblyTests
{
    private const string LibrarySource = """
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus;
        using ResulTus.Mediator;

        namespace SampleLibrary;

        public sealed record LibraryPing(int Value) : IRequest<Result<int>>;

        public sealed class LibraryPingHandler : IRequestHandler<LibraryPing, Result<int>>
        {
            public ValueTask<Result<int>> Handle(LibraryPing request, CancellationToken cancellationToken)
                => new(Result<int>.Success(request.Value * 2));
        }

        public sealed class LibraryPassThroughBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
            where TRequest : IRequest<TResponse>
        {
            public ValueTask<TResponse> Handle(TRequest request, RequestHandlerDelegate<TRequest, TResponse> next, CancellationToken cancellationToken)
                => next(request, cancellationToken);
        }
        """;

    private const string AppSource = """
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus;
        using ResulTus.Mediator;

        namespace SampleApplication;

        public sealed record ApplicationPing(int Value) : IRequest<Result<int>>;

        public sealed class ApplicationPingHandler : IRequestHandler<ApplicationPing, Result<int>>
        {
            public ValueTask<Result<int>> Handle(ApplicationPing request, CancellationToken cancellationToken)
                => new(Result<int>.Success(request.Value + 1));
        }
        """;

    /// <summary>
    /// GIVEN an application referencing a library that declares its own public request, handler
    /// and behavior
    /// WHEN the application generator emits the dispatcher
    /// THEN one mediator dispatches both the application and library requests through the closed
    /// pipeline, with no reflection in the generated source.
    /// </summary>
    [Fact]
    public async Task CompositionRoot_ShouldDispatchDeclaredAndReferencedHandlers()
    {
        var libraryImage = MediatorHarness.EmitLibrary("MediatorSampleLibrary", LibrarySource);
        var library = MediatorHarness.LoadDynamic("MediatorSampleLibrary", libraryImage);
        var run = MediatorHarness.Run(AppSource, ("MediatorSampleLibrary", libraryImage));
        var assembly = run.Emit();
        var mediator = new DynamicMediator(assembly);

        var appResult = await mediator.Send(
            mediator.CreateRequest<Result<int>>("SampleApplication.ApplicationPing", 41),
            TestContext.Current.CancellationToken);
        var libraryRequest = (IRequest<Result<int>>)Activator.CreateInstance(
            library.GetType("SampleLibrary.LibraryPing", throwOnError: true)!,
            21)!;
        var libraryResult = await mediator.Send(libraryRequest, TestContext.Current.CancellationToken);

        appResult.GetValueOrDefault().Should().Be(42);
        libraryResult.GetValueOrDefault().Should().Be(42);

        var banned = new[] { "System.Reflection", "MakeGenericType", "Activator", "GetType(", "typeof(" };
        foreach (var token in banned)
        {
            run.Text.Should().NotContain(token);
        }
    }

    /// <summary>
    /// GIVEN the referenced library declares a public handler
    /// WHEN the application's generated AddResulTusMediator registers into a real container
    /// THEN resolving IMediator and dispatching the library request succeeds.
    /// </summary>
    [Fact]
    public async Task CompositionRoot_ShouldRegisterReferencedHandlerInTheContainer()
    {
        var libraryImage = MediatorHarness.EmitLibrary("MediatorContainerLibrary", LibrarySource);
        var library = MediatorHarness.LoadDynamic("MediatorContainerLibrary", libraryImage);
        var run = MediatorHarness.Run(AppSource, ("MediatorContainerLibrary", libraryImage));
        var assembly = run.Emit();
        var services = new ServiceCollection();
        var extensionType = assembly.GetType(
            "Microsoft.Extensions.DependencyInjection.ResulTusMediatorServiceCollectionExtensions",
            throwOnError: true)!;
        var add = extensionType.GetMethod(
            "AddResulTusMediator",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
        add.Invoke(null, [services, ServiceLifetime.Scoped]);

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var request = (IRequest<Result<int>>)Activator.CreateInstance(
            library.GetType("SampleLibrary.LibraryPing", throwOnError: true)!,
            21)!;

        var result = await mediator.Send(request, TestContext.Current.CancellationToken);

        result.GetValueOrDefault().Should().Be(42);
    }
}
