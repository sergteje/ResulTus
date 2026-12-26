// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;

namespace ResulTus.Union.Tests;

/// <summary>Generic union declarations preserve their types, constraints and generated behavior.</summary>
public class GenericUnionGeneratorTests
{
    private const string DecisionSource = """
        using ResulTus;
        using ResulTus.Union;
        namespace Sample;
        [Union]
        public sealed partial record Decision<T>
        {
            public sealed record Accepted(T Value);
            public sealed record Rejected(Error Error);
        }

        public static class Probe
        {
            public static bool Run()
            {
                Decision<int> accepted = new Decision<int>.Accepted(42);
                Decision<int> same = Decision<int>.FromAccepted(new(42));
                Decision<int> rejected = new Decision<int>.Rejected(Error.NotFound("missing"));
                Decision<string?> nullable = Decision<string?>.FromAccepted(new(null));

                return accepted.IsAccepted && !accepted.IsRejected
                    && accepted.TryGetAccepted(out var a) && a.Value == 42
                    && !accepted.TryGetRejected(out _)
                    && accepted == same && accepted.GetHashCode() == same.GetHashCode()
                    && accepted != rejected && rejected.IsRejected
                    && rejected.TryGetRejected(out var error) && error.Error.Code == "missing"
                    && accepted.Match(x => x.Value, _ => -1) == 42
                    && rejected.Match(_ => "yes", x => x.Error.Code) == "missing"
                    && nullable.TryGetAccepted(out var n) && n.Value is null;
            }
        }
        """;

    /// <summary>Different closed instantiations retain dispatch, discrimination, equality and nullable values.</summary>
    [Fact]
    public void GenericRecord_ShouldCompileAndDispatch()
    {
        var run = UnionGeneratorHarness.Run(DecisionSource);

        run.Diagnostics.Should().BeEmpty();
        run.Sources.Should().ContainSingle().Which.HintName.Should().Be("Sample.Decision.1.g.cs");
        run.Text.Should().Contain("record Decision<T>").And.Contain("private Decision(int tag")
            .And.NotContain("System.Reflection");
        RunProbe(run).Should().Be(true);
    }

    /// <summary>Constraint types, nullable reference constraints, and Match type-parameter collisions compile.</summary>
    [Fact]
    public void ConstrainedGenericClass_ShouldCompileAndDispatch()
    {
        var run = UnionGeneratorHarness.Run("""
            using System;
            using System.Collections.Generic;
            using ResulTus.Union;
            namespace @namespace;
            [Union]
            public partial class @required<TResult, TResult_, @class, TList>
                where TResult : struct
                where TResult_ : unmanaged
                where @class : class?
                where TList : class, IEnumerable<@class>, new()
            {
                public readonly record struct @event(TResult Value);
                public sealed record @struct(TResult_ Value, @class? Text, TList List);
            }

            public static class Probe
            {
                public static bool Run()
                {
                    var first = @required<int, byte, string?, List<string?>>.Fromevent(new(5));
                    var second = @required<int, byte, string?, List<string?>>.Fromstruct(new(7, null, new()));
                    return first.Isevent && first.TryGetevent(out var e) && e.Value == 5
                        && first.Match(x => x.Value, _ => 0) == 5
                        && second.Match(_ => false, x => x.Value == 7 && x.Text is null)
                        && first == @required<int, byte, string?, List<string?>>.Fromevent(new(5))
                        && first != second;
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        run.Sources.Should().ContainSingle().Which.HintName.Should().Be("namespace.required.4.g.cs");
        run.Text.Should().Contain("Match<TResult__>").And.Contain("where @class : class?")
            .And.Contain("where TResult : struct").And.Contain("where TResult_ : unmanaged");
        run.Compilation.GetDiagnostics(TestContext.Current.CancellationToken).Should().NotContain(d => d.Id == "CS0693");
        RunProbe(run, "namespace.Probe").Should().Be(true);
    }

    /// <summary>Metadata arities and namespaces produce distinct source names and repeatable output.</summary>
    [Fact]
    public void GenericMetadataIdentity_ShouldBeUniqueAndDeterministic()
    {
        const string source = """
            using ResulTus.Union;
            namespace First
            {
                [Union] public partial class Decision { public record A; public record B; }
                [Union] public partial class Decision<T> { public record A(T Value); public record B; }
                [Union] public partial class Decision<T, U> where T : notnull where U : T
                { public record A(T Value); public record B(U Value); }
            }
            namespace Second
            {
                [Union] public partial record Decision<T> { public record A(T Value); public record B; }
            }
            """;

        var first = UnionGeneratorHarness.Run(source);
        var second = UnionGeneratorHarness.Run(source);
        first.Diagnostics.Should().BeEmpty();
        first.ShouldCompile();
        first.Sources.Select(x => x.HintName).Should().BeEquivalentTo(
            new[] { "First.Decision.g.cs", "First.Decision.1.g.cs", "First.Decision.2.g.cs", "Second.Decision.1.g.cs" });
        first.Sources.Select(x => (x.HintName, x.Text))
            .Should().Equal(second.Sources.Select(x => (x.HintName, x.Text)));
    }

    /// <summary>No branch can be omitted from Match on a closed instantiation.</summary>
    [Fact]
    public void GenericMatch_ShouldRejectMissingBranch()
    {
        var run = UnionGeneratorHarness.Run(DecisionSource + """

            public static class InvalidProbe
            {
                public static int Run(Decision<int> x) => x.Match<int>(a => a.Value);
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        run.OutputErrors.Should().Contain(d => d.Id == "CS7036");
    }

    /// <summary>Independent generic or ref-like nested variants remain unsupported.</summary>
    [Theory]
    [InlineData("public record A<U>(U Value); public record B;")]
    [InlineData("public ref struct A { } public record B;")]
    public void UnsupportedGenericUnionVariants_ShouldReportResultUnion004(string variants)
    {
        var run = UnionGeneratorHarness.Run("using ResulTus.Union;\n[Union] public partial class Decision<T> { " + variants + " }");
        run.Diagnostics.Should().Contain(d => d.Id == "RESULTUNION004");
        run.Sources.Should().BeEmpty();
    }

    private static object? RunProbe(GeneratorRun run, string typeName = "Sample.Probe")
        => run.Emit().GetType(typeName)!.GetMethod("Run")!.Invoke(null, null);
}
