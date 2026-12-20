// Copyright (c) ResulTus. All rights reserved.

using System.Reflection;

namespace ResulTus.Mediator.Tests;

/// <summary>
/// DI contract: the generated extension registers the mediator, its handlers and its closed
/// behaviors with one lifetime; the generated mediator resolves them through the provider so
/// constructor dependencies flow from the container.
/// </summary>
public class MediatorDependencyInjectionTests
{
    private const string Source = """
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus;
        using ResulTus.Mediator;

        namespace Sample;

        public sealed class GreetingFormatter
        {
            public string Format(string value) => "formatted:" + value;
        }

        public sealed record FormatRequest(string Value) : IRequest<Result<string>>;

        public sealed class FormatRequestHandler : IRequestHandler<FormatRequest, Result<string>>
        {
            private readonly GreetingFormatter _formatter;

            public FormatRequestHandler(GreetingFormatter formatter) => _formatter = formatter;

            public ValueTask<Result<string>> Handle(FormatRequest request, CancellationToken cancellationToken)
                => new(Result<string>.Success(_formatter.Format(request.Value)));
        }
        """;

    /// <summary>
    /// GIVEN a handler with a constructor dependency registered in the container
    /// WHEN AddResulTusMediator and the provider resolve IMediator and send a request
    /// THEN the dependency is injected and the handler's response is returned.
    /// </summary>
    [Fact]
    public async Task AddResulTusMediator_ShouldInjectHandlerDependencies()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var services = CreateServices(assembly, ServiceLifetime.Scoped);

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var request = (IRequest<Result<string>>)Activator.CreateInstance(
            assembly.GetType("Sample.FormatRequest", throwOnError: true)!,
            "x")!;

        var result = await mediator.Send(request, TestContext.Current.CancellationToken);

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be("formatted:x");
    }

    /// <summary>
    /// GIVEN the generated AddResulTusMediator with the default scoped lifetime
    /// WHEN IMediator is resolved twice in one scope and once in another scope
    /// THEN the same scope shares the mediator and another scope gets a different instance.
    /// </summary>
    [Fact]
    public void AddResulTusMediator_ShouldShareTheMediatorWithinOneScope()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var services = CreateServices(assembly, ServiceLifetime.Scoped);

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();

        var first = firstScope.ServiceProvider.GetRequiredService<IMediator>();
        var second = firstScope.ServiceProvider.GetRequiredService<IMediator>();
        var other = secondScope.ServiceProvider.GetRequiredService<IMediator>();

        second.Should().BeSameAs(first);
        other.Should().NotBeSameAs(first);
    }

    /// <summary>
    /// GIVEN the generated AddResulTusMediator with the transient lifetime
    /// WHEN IMediator is resolved twice from the root provider
    /// THEN each resolution returns a different mediator.
    /// </summary>
    [Fact]
    public void AddResulTusMediator_ShouldHonorTheRequestedLifetime()
    {
        var assembly = MediatorHarness.Run(Source).Emit();
        var services = CreateServices(assembly, ServiceLifetime.Transient);

        using var provider = services.BuildServiceProvider(validateScopes: true);

        var first = provider.GetRequiredService<IMediator>();
        var second = provider.GetRequiredService<IMediator>();

        second.Should().NotBeSameAs(first);
    }

    private static IServiceCollection CreateServices(Assembly assembly, ServiceLifetime lifetime)
    {
        var services = new ServiceCollection();
        var formatterType = assembly.GetType("Sample.GreetingFormatter", throwOnError: true)!;
        ((IList<ServiceDescriptor>)services).Add(
            new ServiceDescriptor(formatterType, Activator.CreateInstance(formatterType)!));
        InvokeAddResulTusMediator(assembly, services, lifetime);
        return services;
    }

    private static void InvokeAddResulTusMediator(
        Assembly assembly,
        IServiceCollection services,
        ServiceLifetime lifetime)
    {
        var extensionType = assembly.GetType(
            "Microsoft.Extensions.DependencyInjection.ResulTusMediatorServiceCollectionExtensions",
            throwOnError: true)!;
        var method = extensionType.GetMethod(
            "AddResulTusMediator",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
        method.Invoke(null, [services, lifetime]);
    }
}
