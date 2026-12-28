// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using System.Composition.Hosting;
using System.Reflection;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Text;
using ResulTus.Analyzers.CodeFixes;

namespace ResulTus.Analyzers.Tests;

/// <summary>Exercises the exported IDE fixer using a real C# workspace and compiler.</summary>
public sealed class RedundantBindCodeFixTests
{
    private const string Preamble = """
        using System;
        using ResulTus;
        using ResulTus.Extensions;
        public static class Subject
        {
        """;

    /// <summary>The compiler analyzer never links Workspace/MEF assemblies; the fixer is exported separately.</summary>
    [Fact]
    public void GivenPackagedComponents_WhenComposed_ThenFixerIsDiscoveredSeparately()
    {
        typeof(RedundantBindAnalyzer).Assembly.GetReferencedAssemblies()
            .Should().NotContain(reference =>
                reference.Name!.Contains("Workspaces", StringComparison.Ordinal)
                || reference.Name!.StartsWith("System.Composition", StringComparison.Ordinal));
        using var container = new ContainerConfiguration()
            .WithAssembly(typeof(RedundantBindCodeFixProvider).Assembly)
            .CreateContainer();
        var provider = container.GetExports<CodeFixProvider>().Should().ContainSingle().Subject;
        provider.Should().BeOfType<RedundantBindCodeFixProvider>();
        provider.FixableDiagnosticIds.Should().Equal("RESULT004");
        provider.GetFixAllProvider().Should().NotBeNull();
    }

    /// <summary>Reduced/static calls and explicit type arguments preserve the original lambda structure and trivia.</summary>
    [Theory]
    [InlineData("result.Bind(x => Result<string>.Success(x.ToString()))", "result.Map(x => x.ToString())")]
    [InlineData("result.Bind<int, string>(x => Result<string>.Success(x.ToString()))", "result.Map<int, string>(x => x.ToString())")]
    [InlineData("ResultExtensions.Bind(result, x => Result<string>.Success(x.ToString()))", "ResultExtensions.Map(result, x => x.ToString())")]
    [InlineData("result.Bind(x => { return Result<string>.Success(x.ToString()); })", "result.Map(x => { return x.ToString(); })")]
    [InlineData("result./*name*/Bind(x => Result<string>.Success(x /*value*/.ToString()))", "result./*name*/Map(x => x /*value*/.ToString())")]
    public async Task GivenEquivalentCall_WhenFixed_ThenCompilesAndPreservesShape(string original, string expected)
    {
        var source = Preamble + "\npublic static Result<string> Run(Result<int> result) => " + original + ";\n}";
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source);
        var diagnostic = (await Diagnostics(document)).Should().ContainSingle().Subject;
        var provider = new RedundantBindCodeFixProvider();
        var action = (await Actions(provider, document, diagnostic)).Should().ContainSingle().Subject;
        var changed = await Apply(document, action);
        (await changed.GetTextAsync(TestContext.Current.CancellationToken)).ToString().Should().Contain(expected);
        (await Diagnostics(changed)).Should().BeEmpty();
    }

    /// <summary>Nonidentity conversions, target typing and unsupported forms remain diagnostics, not automatic fixes.</summary>
    [Theory]
    [InlineData("Result<long>", "Result<int>", "result.Bind(x => Result<long>.Success(x))")]
    [InlineData("Result<object>", "Result<int>", "result.Bind(x => Result<object>.Success(x))")]
    [InlineData("Result<string?>", "Result<int>", "result.Bind(x => Result<string?>.Success(null))")]
    [InlineData("Result<string>", "Result<int>", "result.Bind(bind: x => Result<string>.Success(x.ToString()))")]
    [InlineData("Result<string>", "Result<int>", "result.Bind(x => Result</*wrapper*/string>.Success(x.ToString()))")]
    [InlineData("Result<string>", "Result<int>", "result.Bind(Result<string> (int x) => Result<string>.Success(x.ToString()))")]
    [InlineData("Result", "Result<int>", "result.Bind(x => Result.Success())")]
    [InlineData("Result<string>", "Result<int>", "result.Bind(x => Result<string>\n.Success(x.ToString()))")]
    public async Task GivenUnprovenCall_WhenDiagnosed_ThenNoFix(string output, string input, string expression)
    {
        var source = Preamble + "\npublic static " + output + " Run(" + input + " result) => " + expression + ";\n}";
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source);
        var diagnostic = (await Diagnostics(document)).Should().ContainSingle().Subject;
        (await Actions(new RedundantBindCodeFixProvider(), document, diagnostic)).Should().BeEmpty();
    }

    /// <summary>The existing analyzer does not report other extension classes; their scope remains unchanged.</summary>
    [Theory]
    [InlineData("Result<string, string>", "Result<int, string>", "result.Bind(x => Result<string, string>.Success(x.ToString()))")]
    [InlineData("Result<string>", "Result", "result.Bind(() => Result<string>.Success(\"x\"))")]
    public async Task GivenOtherResultTier_WhenAnalyzed_ThenRuleScopeIsUnchanged(string output, string input, string expression)
    {
        var source = Preamble + "\npublic static " + output + " Run(" + input + " result) => " + expression + ";\n}";
        using var workspace = new AdhocWorkspace();
        (await Diagnostics(CreateDocument(workspace, source))).Should().BeEmpty();
    }

    /// <summary>Source-defined competing Map extensions cannot hijack the proposed replacement.</summary>
    [Fact]
    public async Task GivenDifferentMapOverload_WhenDiagnosed_ThenNoFix()
    {
        const string source = Preamble + """
            public static Result<string> Run(Result<int> result)
                => result.Bind(x => Result<string>.Success(x.ToString()));
            }
            public static class Competing
            {
                public static Result<string> Map(this Result<int> result, Func<int, string> map)
                    => Result<string>.Success("wrong");
            }
            """;
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source);
        var diagnostic = (await Diagnostics(document)).Should().ContainSingle().Subject;
        (await Actions(new RedundantBindCodeFixProvider(), document, diagnostic)).Should().BeEmpty();
    }

    /// <summary>Captured source text and expression trees can observe the transformation itself.</summary>
    [Fact]
    public async Task GivenObservableSourceShape_WhenDiagnosed_ThenNoFix()
    {
        const string source = Preamble + """
            private static string Capture(Result<string> result,
                [System.Runtime.CompilerServices.CallerArgumentExpression("result")] string text = "") => text;
            public static string CaptureCall(Result<int> result)
                => Capture(result.Bind(x => Result<string>.Success(x.ToString())));
            public static System.Linq.Expressions.Expression<Func<Result<int>, Result<string>>> Quote()
                => result => result.Bind(x => Result<string>.Success(x.ToString()));
            }
            """;
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source);
        var diagnostics = await Diagnostics(document);
        diagnostics.Should().HaveCount(2);
        foreach (var diagnostic in diagnostics)
            (await Actions(new RedundantBindCodeFixProvider(), document, diagnostic)).Should().BeEmpty();
    }

    /// <summary>Real Fix All fixes safe independent occurrences and leaves an unsafe diagnostic alone.</summary>
    [Fact]
    public async Task GivenMixedDiagnostics_WhenFixedAll_ThenOnlySafeCallsChange()
    {
        const string source = Preamble + """
            public static Result<string> First(Result<int> result)
                => result.Bind(x => Result<string>.Success(x.ToString()));
            public static Result<int> Second(Result<int> result)
                => result.Bind(x => Result<int>.Success(x + 1));
            public static Result<long> Unsafe(Result<int> result)
                => result.Bind(x => Result<long>.Success(x));
            }
            """;
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source);
        var diagnostics = await Diagnostics(document);
        diagnostics.Should().HaveCount(3);
        var provider = new RedundantBindCodeFixProvider();
        var action = (await Actions(provider, document, diagnostics.OrderBy(d => d.Location.SourceSpan.Start).First())).Should().ContainSingle().Subject;
        var context = new FixAllContext(document, provider, FixAllScope.Document, action.EquivalenceKey!,
            provider.FixableDiagnosticIds, new DocumentDiagnostics(diagnostics), TestContext.Current.CancellationToken);
        var fix = await provider.GetFixAllProvider().GetFixAsync(context);
        fix.Should().NotBeNull();
        var changed = await Apply(document, fix!);
        var text = (await changed.GetTextAsync(TestContext.Current.CancellationToken)).ToString();
        text.Should().Contain("result.Map(x => x.ToString())").And.Contain("result.Map(x => x + 1)")
            .And.Contain("result.Bind(x => Result<long>.Success(x))");
        (await Diagnostics(changed)).Should().ContainSingle();
    }

    /// <summary>The rewritten code executes the receiver and success selector once; failures skip it and preserve the error.</summary>
    [Fact]
    public async Task GivenSideEffects_WhenFixed_ThenOriginalOutcomeAndEvaluationAreEqual()
    {
        const string source = Preamble + """
            private static int receiverCalls;
            private static int selectorCalls;
            private static Result<int> Source(bool success)
            {
                receiverCalls++;
                return success ? Result<int>.Success(3) : Result<int>.Failure(Error.Failure("DEMO"));
            }
            private static string Select(int x)
            {
                selectorCalls++;
                return (x + 1).ToString();
            }
            private static Result<string> Run(bool success)
                => Source(success).Bind(x => Result<string>.Success(Select(x)));
            public static string Probe()
            {
                var success = Run(true);
                var failure = Run(false);
                success.TryGetValue(out var value, out _);
                failure.TryGetValue(out _, out var error);
                return $"{value}:{error.Code}:{receiverCalls}:{selectorCalls}";
            }
            }
            """;
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source);
        var diagnostic = (await Diagnostics(document)).Should().ContainSingle().Subject;
        var action = (await Actions(new RedundantBindCodeFixProvider(), document, diagnostic)).Should().ContainSingle().Subject;
        var changed = await Apply(document, action);
        (await Diagnostics(changed)).Should().BeEmpty();
        (await ExecuteProbe(document)).Should().Be("4:DEMO:2:1");
        (await ExecuteProbe(changed)).Should().Be("4:DEMO:2:1");
    }

    private static Document CreateDocument(AdhocWorkspace workspace, string source)
    {
        var compilation = AnalyzerHarness.CreateCompilation(source);
        var project = workspace.AddProject(ProjectInfo.Create(
            ProjectId.CreateNewId(), VersionStamp.Create(), "FixTest", "FixTest",
            LanguageNames.CSharp, compilationOptions: compilation.Options,
            parseOptions: compilation.SyntaxTrees.Single().Options, metadataReferences: compilation.References));
        return workspace.AddDocument(project.Id, "Source.cs", SourceText.From(source));
    }

    private static async Task<ImmutableArray<Diagnostic>> Diagnostics(Document document)
    {
        var token = TestContext.Current.CancellationToken;
        var compilation = (await document.Project.GetCompilationAsync(token))!;
        compilation.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        return await compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new RedundantBindAnalyzer()))
            .GetAnalyzerDiagnosticsAsync(token);
    }

    private static async Task<List<CodeAction>> Actions(CodeFixProvider provider, Document document, Diagnostic diagnostic)
    {
        var actions = new List<CodeAction>();
        await provider.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostic,
            (action, _) => actions.Add(action), TestContext.Current.CancellationToken));
        return actions;
    }

    private static async Task<Document> Apply(Document document, CodeAction action)
    {
        var operations = await action.GetOperationsAsync(TestContext.Current.CancellationToken);
        return operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetDocument(document.Id)!;
    }

    private static async Task<string> ExecuteProbe(Document document)
    {
        var token = TestContext.Current.CancellationToken;
        var compilation = (await document.Project.GetCompilationAsync(token))!;
        using var assembly = new MemoryStream();
        var emitted = compilation.Emit(assembly, cancellationToken: token);
        emitted.Success.Should().BeTrue(string.Join(Environment.NewLine, emitted.Diagnostics));
        return (string)Assembly.Load(assembly.ToArray()).GetType("Subject")!
            .GetMethod("Probe", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null)!;
    }

    private sealed class DocumentDiagnostics(ImmutableArray<Diagnostic> diagnostics) : FixAllContext.DiagnosticProvider
    {
        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
            => Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken)
            => Task.FromResult(Enumerable.Empty<Diagnostic>());

        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken)
            => Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);
    }
}
