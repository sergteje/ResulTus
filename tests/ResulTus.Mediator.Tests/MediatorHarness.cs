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
        return Assembly.Load(stream.ToArray());
    }
}

/// <summary>Runs <see cref="MediatorGenerator"/> the way a consumer build would.</summary>
internal static class MediatorHarness
{
    private const string AssemblyName = "MediatorTestAssembly";

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private static readonly CSharpCompilationOptions CompilationOptions = new(
        OutputKind.DynamicallyLinkedLibrary,
        optimizationLevel: OptimizationLevel.Release,
        nullableContextOptions: NullableContextOptions.Enable);

    private static readonly ImmutableArray<MetadataReference> References = CreateReferences();

    public static GeneratorRun Run(string source)
    {
        var compilation = CSharpCompilation.Create(
            AssemblyName,
            [CSharpSyntaxTree.ParseText(source, ParseOptions)],
            References,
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

        return references.ToImmutable();
    }
}

/// <summary>Instantiates the generated mediator and requests from an emitted test assembly.</summary>
internal sealed class DynamicMediator
{
    private readonly Assembly _assembly;
    private readonly IMediator _mediator;

    internal DynamicMediator(Assembly assembly)
    {
        _assembly = assembly;
        var mediatorType = assembly.GetType(
            "ResulTus.Mediator.Generated.GeneratedMediator",
            throwOnError: true)!;
        _mediator = (IMediator)Activator.CreateInstance(mediatorType)!;
    }

    internal IRequest<TResponse> CreateRequest<TResponse>(string typeName, params object?[] arguments)
        => (IRequest<TResponse>)Activator.CreateInstance(
            _assembly.GetType(typeName, throwOnError: true)!,
            arguments)!;

    internal ValueTask<TResponse> Send<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default)
        => _mediator.Send(request, cancellationToken);

    internal object? ReadStaticField(string typeName, string fieldName)
        => _assembly.GetType(typeName, throwOnError: true)!
            .GetField(fieldName, BindingFlags.Public | BindingFlags.Static)!
            .GetValue(null);
}
