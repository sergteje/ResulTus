// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ResulTus.Contracts.Tests;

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
        return ContractGeneratorHarness.LoadDynamic(Compilation.AssemblyName!, stream.ToArray());
    }
}

/// <summary>Runs <c>ContractGenerator</c> the way a consumer build would.</summary>
internal static class ContractGeneratorHarness
{
    private const string ProbeSuffix = """

        internal static class __ContractProbe
        {
            public static string Describe<T>(global::ResulTus.Result<T, global::ResulTus.Validation.ValidationErrors> result)
            {
                if (result.IsSuccess)
                {
                    return "ok";
                }

                result.TryGetError(out var errors);
                return global::System.String.Join(
                    "|",
                    global::System.Linq.Enumerable.Select(
                        errors!.Issues,
                        static issue => issue.Field + ":" + issue.Message + ":" + (issue.Code ?? "<null>")));
            }
        }
        """;

    private static int _assemblyCounter;

    private static readonly Dictionary<string, Assembly> LoadedAssemblies = new(StringComparer.Ordinal);

    static ContractGeneratorHarness()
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

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private static readonly CSharpCompilationOptions CompilationOptions = new(
        OutputKind.DynamicallyLinkedLibrary,
        optimizationLevel: OptimizationLevel.Release,
        nullableContextOptions: NullableContextOptions.Enable);

    private static readonly ImmutableArray<MetadataReference> References = CreateReferences();

    public static GeneratorRun Run(string source, params MetadataReference[] additionalReferences)
    {
        var assemblyName = "ContractTestAssembly" + Interlocked.Increment(ref _assemblyCounter);
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source + ProbeSuffix, ParseOptions)],
            References.AddRange(additionalReferences),
            CompilationOptions);

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new ResulTus.Contracts.SourceGenerators.ContractGenerator().AsSourceGenerator() },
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

    public static (GeneratorRun First, GeneratorRun Second, ImmutableArray<IncrementalStepRunReason> Reasons)
        RunAfterUnrelatedEdit(string source)
    {
        var unit = CSharpSyntaxTree.ParseText(source + ProbeSuffix, ParseOptions);
        var unrelated = CSharpSyntaxTree.ParseText("internal class Unrelated { }", ParseOptions);
        var compilation = CSharpCompilation.Create("ContractIncrementalTest", [unit, unrelated], References, CompilationOptions);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new ResulTus.Contracts.SourceGenerators.ContractGenerator().AsSourceGenerator() },
            parseOptions: ParseOptions,
            driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));

        var token = TestContext.Current.CancellationToken;
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var firstOutput, out _, token);
        var first = ReadRun(driver.GetRunResult(), firstOutput);
        var changed = compilation.ReplaceSyntaxTree(unrelated,
            CSharpSyntaxTree.ParseText("internal class Unrelated { public int Number { get; set; } }", ParseOptions));
        driver = driver.RunGeneratorsAndUpdateCompilation(changed, out var secondOutput, out _, token);
        var secondResult = driver.GetRunResult();
        var reasons = secondResult.Results.SelectMany(result => result.TrackedOutputSteps.Values)
            .SelectMany(steps => steps)
            .SelectMany(step => step.Outputs)
            .Select(output => output.Reason).ToImmutableArray();
        return (first, ReadRun(secondResult, secondOutput), reasons);
    }

    private static GeneratorRun ReadRun(GeneratorDriverRunResult result, Compilation output)
        => new(
            result.Results.SelectMany(run => run.GeneratedSources)
                .Select(generated => new GeneratedSource(generated.HintName, generated.SourceText.ToString()))
                .ToImmutableArray(),
            result.Diagnostics,
            output);

    public static object? Invoke(Assembly assembly, string typeName, string methodName, params object?[] arguments)
        => assembly.GetType(typeName, throwOnError: true)!
            .GetMethod(methodName, BindingFlags.Public | BindingFlags.Static)!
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
        references.Add(MetadataReference.CreateFromFile(typeof(Validation.ValidationErrors).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(ContractAttribute).Assembly.Location));

        return references.ToImmutable();
    }
}
