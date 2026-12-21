// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ResulTus.Contracts.SourceGenerators;
using ResulTus.Mediator.SourceGenerators;

namespace ResulTus.Contracts.Mediator.Tests;

/// <summary>
/// End-to-end compilation where both source generators emit the validator and the mediator
/// dispatcher, and the Mediator generator discovers the open generic behavior from this package.
/// </summary>
public class ContractMediatorIntegrationTests
{
    private const string Source = """
        using System.Threading;
        using System.Threading.Tasks;
        using Microsoft.Extensions.DependencyInjection;
        using ResulTus;
        using ResulTus.Contracts;
        using ResulTus.Contracts.Mediator;
        using ResulTus.Mediator;

        namespace Sample;

        [Contract]
        public sealed class CreateItem : IRequest<Result<string>>
        {
            [ContractRequired]
            public string? Name { get; set; }
        }

        public sealed class CreateItemHandler : IRequestHandler<CreateItem, Result<string>>
        {
            public static int Calls;

            public ValueTask<Result<string>> Handle(CreateItem request, CancellationToken cancellationToken)
            {
                Calls++;
                return new(Result<string>.Success("made:" + request.Name));
            }
        }

        public static class Probe
        {
            public static string Run(string? name)
            {
                var services = new ServiceCollection();
                services.AddContractResultValidation<CreateItem, string>(CreateItemValidator.Instance);
                services.AddResulTusMediator();
                using var provider = services.BuildServiceProvider();
                using var scope = provider.CreateScope();
                var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
                var result = mediator.Send(new CreateItem { Name = name }).GetAwaiter().GetResult();
                return result.Match(
                    value => "ok:" + value + ":" + CreateItemHandler.Calls,
                    error => "error:" + error.Code + ":" + CreateItemHandler.Calls);
            }
        }
        """;

    private static int _assemblyCounter;

    private static readonly Dictionary<string, Assembly> LoadedAssemblies = new(StringComparer.Ordinal);

    static ContractMediatorIntegrationTests()
    {
        AssemblyLoadContext.Default.Resolving += (_, name) =>
            name.Name is not null && LoadedAssemblies.TryGetValue(name.Name, out var assembly)
                ? assembly
                : null;
    }

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private static readonly CSharpCompilationOptions CompilationOptions = new(
        OutputKind.DynamicallyLinkedLibrary,
        optimizationLevel: OptimizationLevel.Release,
        nullableContextOptions: NullableContextOptions.Enable);

    private static readonly ImmutableArray<MetadataReference> References = CreateReferences();

    /// <summary>
    /// GIVEN a contract request and its handler WHEN both generators run THEN the mediator validates
    /// through the generated validator, short-circuiting invalid requests and dispatching valid ones.
    /// </summary>
    [Fact]
    public void GeneratedMediator_ShouldValidateContractRequestsThroughGeneratedValidator()
    {
        var assemblyName = "ContractMediatorIntegration" + Interlocked.Increment(ref _assemblyCounter);
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(Source, ParseOptions, cancellationToken: TestContext.Current.CancellationToken)],
            References,
            CompilationOptions);

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[]
            {
                new ContractGenerator().AsSourceGenerator(),
                new MediatorGenerator().AsSourceGenerator(),
            },
            parseOptions: ParseOptions);

        driver = driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out var output,
            out var driverDiagnostics,
            TestContext.Current.CancellationToken);

        driverDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        driver.GetRunResult().Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var errors = output.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToArray();
        errors.Should().BeEmpty(
            "the generated mediator and validator must compile together; errors were:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, errors.Select(error => error.ToString())));

        using var stream = new MemoryStream();
        var emit = output.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        emit.Success.Should().BeTrue(string.Join(
            Environment.NewLine,
            emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

        var assembly = AssemblyLoadContext.Default.LoadFromStream(new MemoryStream(stream.ToArray()));
        LoadedAssemblies[assemblyName] = assembly;

        var probe = assembly.GetType("Sample.Probe", throwOnError: true)!;
        var run = probe.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!;

        run.Invoke(null, [null]).Should().Be("error:Validation.Failed:0");
        run.Invoke(null, ["Ann"]).Should().Be("ok:made:Ann:1");
    }

    private static ImmutableArray<MetadataReference> CreateReferences()
    {
        var references = ImmutableArray.CreateBuilder<MetadataReference>();

        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string trusted)
        {
            foreach (var path in trusted.Split(Path.PathSeparator))
            {
                if (path.Length > 0)
                {
                    references.Add(MetadataReference.CreateFromFile(path));
                }
            }
        }

        references.Add(MetadataReference.CreateFromFile(typeof(Result).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(ValidationErrors).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(IPipelineBehavior<,>).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(ServiceCollection).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(ContractAttribute).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(ContractValidationBehavior<,>).Assembly.Location));

        return references.ToImmutable();
    }
}
