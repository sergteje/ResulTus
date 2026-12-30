// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ResulTus.Mapper.Tests;

/// <summary>One file the generator produced.</summary>
internal sealed record GeneratedSource(string HintName, string Text);

/// <summary>The result of one generator run over a complete compilation unit.</summary>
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
        return MapperGeneratorHarness.LoadDynamic(Compilation.AssemblyName!, stream.ToArray());
    }
}

/// <summary>Runs <c>MapperGenerator</c> the way a consumer build would.</summary>
internal static class MapperGeneratorHarness
{
    private static int _assemblyCounter;

    private static readonly Dictionary<string, Assembly> LoadedAssemblies = new(StringComparer.Ordinal);

    static MapperGeneratorHarness()
    {
        AssemblyLoadContext.Default.Resolving += (_, name) =>
            name.Name is not null && LoadedAssemblies.TryGetValue(name.Name, out var assembly)
                ? assembly
                : null;
    }

    internal static Assembly LoadDynamic(string name, byte[] image)
    {
        var assembly = AssemblyLoadContext.Default.LoadFromStream(new MemoryStream(image));
        LoadedAssemblies[name] = assembly;
        return assembly;
    }

    internal static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private static readonly CSharpCompilationOptions CompilationOptions = new(
        OutputKind.DynamicallyLinkedLibrary,
        optimizationLevel: OptimizationLevel.Release,
        nullableContextOptions: NullableContextOptions.Enable);

    private static readonly ImmutableArray<MetadataReference> References = CreateReferences();

    internal static CSharpCompilation CreateCompilation(string source, string? assemblyName = null)
        => CSharpCompilation.Create(
            assemblyName ?? "MapperTestAssembly" + Interlocked.Increment(ref _assemblyCounter),
            [CSharpSyntaxTree.ParseText(source, ParseOptions, cancellationToken: TestContext.Current.CancellationToken)],
            References,
            CompilationOptions);

    internal static GeneratorDriver CreateDriver(bool trackSteps = false)
        => CSharpGeneratorDriver.Create(
            new[] { new ResulTus.Mapper.SourceGenerators.MapperGenerator().AsSourceGenerator() },
            parseOptions: ParseOptions,
            driverOptions: new GeneratorDriverOptions(
                IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: trackSteps));

    public static GeneratorRun Run(string source, bool withUnion = false)
    {
        var compilation = CreateCompilation(source);
        var driver = withUnion
            ? CSharpGeneratorDriver.Create(
                new ISourceGenerator[]
                {
                    new ResulTus.Mapper.SourceGenerators.MapperGenerator().AsSourceGenerator(),
                    new ResulTus.Union.SourceGenerators.UnionGenerator().AsSourceGenerator(),
                },
                parseOptions: ParseOptions)
            : CreateDriver();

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

    public static object CreateMapper(Assembly assembly, string typeName)
        => Activator.CreateInstance(assembly.GetType(typeName, throwOnError: true)!)!;

    public static object? InvokeStatic(
        Assembly assembly,
        string typeName,
        string methodName,
        params object?[] arguments)
        => assembly.GetType(typeName, throwOnError: true)!
            .GetMethod(methodName)!
            .Invoke(null, arguments);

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
        references.Add(MetadataReference.CreateFromFile(typeof(Union.Option<>).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(MapperAttribute).Assembly.Location));

        return references.ToImmutable();
    }
}
