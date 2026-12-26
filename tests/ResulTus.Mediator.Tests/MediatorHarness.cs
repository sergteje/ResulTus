// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using System.Reflection;

namespace ResulTus.Mediator.Tests;

/// <summary>One file the generator produced.</summary>
/// <param name="HintName">The hint name of the generated file.</param>
/// <param name="Text">The file's contents.</param>
internal sealed record GeneratedSource(string HintName, string Text);

/// <summary>The result of one generator run over a complete compilation unit.</summary>
/// <param name="Sources">Every file the generator produced.</param>
/// <param name="Diagnostics">Every diagnostic the generator reported.</param>
/// <param name="Compilation">The compilation after the generated files were added to it.</param>
internal sealed record GeneratorRun(
    ImmutableArray<GeneratedSource> Sources,
    ImmutableArray<Diagnostic> Diagnostics,
    Compilation Compilation)
{
    public string Text => string.Join("\n", Sources.Select(source => source.Text));

    public ImmutableArray<Diagnostic> OutputErrors => Compilation
        .GetDiagnostics(TestContext.Current.CancellationToken)
        .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
        .ToImmutableArray();

    public void ShouldCompile()
    {
        OutputErrors.Should().BeEmpty(
            "the generated code must compile with the declared types; errors were:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, OutputErrors.Select(error => error.ToString())));
    }

    public Assembly Emit()
    {
        ShouldCompile();

        using var stream = new MemoryStream();
        var emit = Compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        emit.Success.Should().BeTrue(
            "the compilation must emit before its behaviour can be observed; errors were:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        return MediatorHarness.LoadDynamic(Compilation.AssemblyName!, stream.ToArray());
    }
}

/// <summary>Runs <see cref="MediatorGenerator"/> the way a consumer build would.</summary>
internal static class MediatorHarness
{
    private static int _assemblyCounter;

    private static readonly System.Collections.Generic.Dictionary<string, Assembly> LoadedAssemblies = new(StringComparer.Ordinal);

    static MediatorHarness()
    {
        System.Runtime.Loader.AssemblyLoadContext.Default.Resolving += (_, name) =>
            name.Name is not null && LoadedAssemblies.TryGetValue(name.Name, out var assembly)
                ? assembly
                : null;
    }

    internal static Assembly LoadDynamic(string name, byte[] image)
    {
        var assembly = System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromStream(new MemoryStream(image));
        LoadedAssemblies[name] = assembly;
        return assembly;
    }

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private static readonly CSharpCompilationOptions CompilationOptions = new(
        OutputKind.DynamicallyLinkedLibrary,
        optimizationLevel: OptimizationLevel.Release,
        nullableContextOptions: NullableContextOptions.Enable);

    private static readonly ImmutableArray<MetadataReference> References = CreateReferences();

    public static GeneratorRun Run(string source, params (string Name, byte[] Image)[] libraries)
        => RunWithReferences(source, References, libraries);

    internal static GeneratorRun RunWithoutMediatorRuntime(string source)
        => RunWithReferences(source,
            References.Where(reference => !string.Equals(
                reference.Display, typeof(IMediator).Assembly.Location, StringComparison.OrdinalIgnoreCase)).ToImmutableArray(),
            []);

    private static GeneratorRun RunWithReferences(string source, ImmutableArray<MetadataReference> references, (string Name, byte[] Image)[] libraries)
    {
        if (libraries.Length > 0)
        {
            var builder = ImmutableArray.CreateBuilder<MetadataReference>();
            builder.AddRange(References);
            foreach (var library in libraries)
            {
                builder.Add(MetadataReference.CreateFromImage(library.Image));
            }

            references = builder.ToImmutable();
        }

        var assemblyName = "MediatorTestAssembly" + Interlocked.Increment(ref _assemblyCounter);
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source, ParseOptions)],
            references,
            CompilationOptions);

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new MediatorGenerator().AsSourceGenerator() },
            parseOptions: ParseOptions);

        driver = driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out var output,
            out _,
            TestContext.Current.CancellationToken);

        var result = driver.GetRunResult();

        return new GeneratorRun(
            result.Results
                .SelectMany(run => run.GeneratedSources)
                .Select(generated => new GeneratedSource(generated.HintName, generated.SourceText.ToString()))
                .ToImmutableArray(),
            result.Diagnostics,
            output);
    }

    public static byte[] EmitLibrary(string assemblyName, string source)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source, ParseOptions)],
            References,
            CompilationOptions);

        using var stream = new MemoryStream();
        var emit = compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        emit.Success.Should().BeTrue(
            "the referenced library must emit; errors were:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        return stream.ToArray();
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

        references.Add(MetadataReference.CreateFromFile(typeof(IMediator).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(Result).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(ServiceCollection).Assembly.Location));

        return references.ToImmutable();
    }
}

/// <summary>Instantiates the generated mediator and requests from an emitted test assembly.</summary>
internal sealed class DynamicMediator
{
    private readonly Assembly _assembly;

    internal DynamicMediator(Assembly assembly)
    {
        _assembly = assembly;
        var mediatorType = assembly.GetType(
            "ResulTus.Mediator.Generated.GeneratedMediator",
            throwOnError: true)!;
        Mediator = (IMediator)Activator.CreateInstance(
            mediatorType,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            binder: null,
            args: new object?[] { new TestServiceProvider(assembly) },
            culture: null)!;
    }

    internal IMediator Mediator { get; }

    internal IRequest<TResponse> CreateRequest<TResponse>(string typeName, params object?[] arguments)
        => (IRequest<TResponse>)Activator.CreateInstance(
            _assembly.GetType(typeName, throwOnError: true)!,
            arguments)!;

    internal ValueTask<TResponse> Send<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default)
        => Mediator.Send(request, cancellationToken);

    internal object? ReadStaticField(string typeName, string fieldName)
        => _assembly.GetType(typeName, throwOnError: true)!
            .GetField(fieldName, BindingFlags.Public | BindingFlags.Static)!
            .GetValue(null);
}

/// <summary>
/// A ServiceProvider for the dynamically compiled types: it constructs each parameterless
/// handler or behavior once and returns the same instance afterwards.
/// </summary>
internal sealed class TestServiceProvider : IServiceProvider
{
    private readonly Assembly _assembly;
    private readonly Dictionary<Type, object> _instances = [];

    internal TestServiceProvider(Assembly assembly)
    {
        _assembly = assembly;
    }

    public object? GetService(Type serviceType)
    {
        if (_instances.TryGetValue(serviceType, out var existing))
        {
            return existing;
        }

        if (serviceType.IsAbstract || serviceType.IsInterface)
        {
            return null;
        }

        try
        {
            var instance = Activator.CreateInstance(serviceType)!;
            _instances.Add(serviceType, instance);
            return instance;
        }
        catch (MissingMethodException)
        {
            return null;
        }
    }
}
