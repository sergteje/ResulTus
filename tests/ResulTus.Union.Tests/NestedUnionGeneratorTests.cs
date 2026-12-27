// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Union.Tests;

/// <summary>Nested generated unions retain their containing declarations, identity and behavior.</summary>
public class NestedUnionGeneratorTests
{
    private const string NestedSource = """
        using ResulTus.Union;
        namespace @namespace;

        public partial record Envelope<TResult>(TResult Value) where TResult : notnull
        {
            public readonly partial record struct @event<TItem> where TItem : class?
            {
                [Union]
                public sealed partial record @class<TNumber> where TNumber : unmanaged
                {
                    public sealed record Accepted(TResult Outer, TItem? Item, TNumber Number);
                    public sealed record Rejected(string Reason);
                }
            }
        }

        public static class Probe
        {
            public static bool Run()
            {
                Envelope<int>.@event<string?>.@class<byte> value = new Envelope<int>.@event<string?>.@class<byte>.Accepted(42, null, 7);
                var same = Envelope<int>.@event<string?>.@class<byte>.FromAccepted(new(42, null, 7));
                var rejected = Envelope<int>.@event<string?>.@class<byte>.FromRejected(new("missing"));
                return value.IsAccepted && !value.IsRejected
                    && value.TryGetAccepted(out var accepted) && accepted.Outer == 42 && accepted.Item is null
                    && !value.TryGetRejected(out _)
                    && value == same && value.GetHashCode() == same.GetHashCode() && value != rejected
                    && value.Match(x => x.Number, _ => (byte)0) == 7
                    && rejected.Match(_ => "yes", x => x.Reason) == "missing";
            }
        }
        """;

    /// <summary>Multi-level record and readonly record-struct containers retain generic constraints and escaped names.</summary>
    [Fact]
    public void GivenGenericNestedRecord_WhenGenerated_ThenCompilesAndDispatches()
    {
        var run = UnionGeneratorHarness.Run(NestedSource);

        run.Diagnostics.Should().BeEmpty();
        run.Sources.Should().ContainSingle().Which.HintName.Should().Be("nested-union/ns-namespace/Envelope.1/event.1/class.1.g.cs");
        run.Text.Should().Contain("partial record Envelope<TResult>")
            .And.Contain("readonly partial record struct @event<TItem>")
            .And.Contain("where TResult : notnull")
            .And.Contain("where TItem : class?")
            .And.Contain("where TNumber : unmanaged")
            .And.Contain("Match<TResult_>")
            .And.NotContain("System.Reflection");
        run.Compilation.GetDiagnostics(TestContext.Current.CancellationToken).Should().NotContain(d => d.Id == "CS0693");
        RunProbe(run, "namespace.Probe").Should().Be(true);
    }

    /// <summary>Constraints referencing escaped outer type parameters survive multiple declaration levels.</summary>
    [Fact]
    public void GivenOuterTypeParameterConstraints_WhenGenerated_ThenCompiles()
    {
        var run = UnionGeneratorHarness.Run("""
            using ResulTus.Union;
            namespace Sample;
            public abstract partial class Outer<@class> where @class : class
            {
                protected partial class Middle<TChild> where TChild : @class
                {
                    [Union]
                    internal partial class Choice<TValue> where TValue : TChild
                    {
                        public sealed record First(TValue Value);
                        public sealed record Second;
                    }
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("public abstract partial class Outer<@class>")
            .And.Contain("protected partial class Middle<TChild>")
            .And.Contain("where TChild : @class")
            .And.Contain("where TValue : TChild");
        run.ShouldCompile();
    }

    /// <summary>A public nested union cannot expose a variant restricted to its assembly.</summary>
    [Fact]
    public void GivenPublicNestedUnion_WhenVariantIsInternal_ThenVariantDiagnosticIsReported()
    {
        var run = UnionGeneratorHarness.Run("""
            using ResulTus.Union;
            public partial class Outer
            {
                [Union]
                public partial class Choice
                {
                    internal record A;
                    public record B;
                }
            }
            """);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTUNION004");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>A static container can reopen a private nested union; internal containers can expose internal variants.</summary>
    [Fact]
    public void GivenRestrictedAccessibility_WhenGenerated_ThenFactoriesRemainUsable()
    {
        var run = UnionGeneratorHarness.Run("""
            using ResulTus.Union;
            namespace Sample;

            internal static partial class Outer<T> where T : class, new()
            {
                [Union]
                private sealed partial class PrivateChoice
                {
                    public sealed record First(T Value);
                    public sealed record Second;
                }

                [Union]
                public partial class InternalChoice
                {
                    internal readonly record struct First(int Value);
                    public sealed record Second;
                }

                public static bool Run()
                {
                    var first = PrivateChoice.FromFirst(new(new T()));
                    var second = InternalChoice.FromFirst(new(21));
                    return first.IsFirst && first.Match(x => x.Value is not null, _ => false)
                        && second.Match(x => x.Value, _ => 0) == 21
                        && second == InternalChoice.FromFirst(new(21));
                }
            }

            public static class Probe
            {
                public static bool Run() => Outer<object>.Run();
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("internal static partial class Outer<T>")
            .And.Contain("private sealed partial class PrivateChoice");
        RunProbe(run, "Sample.Probe").Should().Be(true);
    }

    /// <summary>Generated source paths distinguish namespaces, container arities, depths and union arities.</summary>
    [Fact]
    public void GivenIdenticalNames_WhenGenerated_ThenHintsAreUniqueAndRepeatable()
    {
        const string source = """
            using ResulTus.Union;
            namespace Sample
            {
                public partial class Outer<T>
                {
                    [Union] public partial class Choice { public record A; public record B; }
                    [Union] public partial class Choice<U> { public record A; public record B; }
                }

                public partial class Outer<T, U>
                {
                    [Union] public partial class Choice { public record A; public record B; }
                    public partial class Nested
                    {
                        [Union] public partial class Choice { public record A; public record B; }
                    }
                }
            }

            namespace Sample.Outer
            {
                [Union] public partial class Choice { public record A; public record B; }
            }
            """;

        var first = UnionGeneratorHarness.Run(source);
        var second = UnionGeneratorHarness.Run(source);
        first.Diagnostics.Should().BeEmpty();
        first.ShouldCompile();
        first.Sources.Select(x => x.HintName).Should().BeEquivalentTo(
            new[]
            {
                "nested-union/ns-Sample/Outer.1/Choice.g.cs",
                "nested-union/ns-Sample/Outer.1/Choice.1.g.cs",
                "nested-union/ns-Sample/Outer.2/Choice.g.cs",
                "nested-union/ns-Sample/Outer.2/Nested/Choice.g.cs",
                "Sample.Outer.Choice.g.cs"
            });
        first.Sources.Select(x => (x.HintName, x.Text))
            .Should().Equal(second.Sources.Select(x => (x.HintName, x.Text)));
    }

    /// <summary>Reusing a generator driver after an edit updates only the changed nested union's output identity.</summary>
    [Fact]
    public void GivenIncrementalEdit_WhenAUnionChanges_ThenStableHintsAndUnchangedOutputRemain()
    {
        const string source = """
            using ResulTus.Union;
            namespace Sample;
            public partial class Outer
            {
                [Union] public partial class First { public record A; public record B; }
                [Union] public partial class Second { public record X; public record Y; }
            }
            """;

        var (before, after) = UnionGeneratorHarness.RunAfterEdit(source, source.Replace("public record A; public record B;", "public record A; public record C;"));
        before.Diagnostics.Should().BeEmpty();
        after.Diagnostics.Should().BeEmpty();
        before.ShouldCompile();
        after.ShouldCompile();
        before.Sources.Select(x => x.HintName).Should().BeEquivalentTo(after.Sources.Select(x => x.HintName));
        before.Sources.Single(x => x.HintName.EndsWith("/Second.g.cs", StringComparison.Ordinal)).Text
            .Should().Be(after.Sources.Single(x => x.HintName.EndsWith("/Second.g.cs", StringComparison.Ordinal)).Text);
        after.Sources.Single(x => x.HintName.EndsWith("/First.g.cs", StringComparison.Ordinal)).Text
            .Should().Contain("FromC").And.NotContain("FromB");
    }

    /// <summary>A nested union still requires one handler for every case.</summary>
    [Fact]
    public void GivenNestedUnion_WhenMatchOmitsBranch_ThenCompilationFails()
    {
        var run = UnionGeneratorHarness.Run(NestedSource + """
            
            public static class InvalidProbe
            {
                public static int Run(Envelope<int>.@event<string>.@class<byte> value) => value.Match<int>(a => a.Number);
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        run.OutputErrors.Should().Contain(d => d.Id == "CS7036");
    }

    /// <summary>Unsupported parent declarations and colliding outer parameter names produce RESULTUNION002 instead of malformed source.</summary>
    [Theory]
    [InlineData("public class Outer")]
    [InlineData("file partial class Outer")]
    [InlineData("public ref partial struct Outer")]
    [InlineData("public partial interface Outer")]
    [InlineData("public partial class Outer<T> where T : allows ref struct")]
    [InlineData("public partial class Outer<Match>")]
    public void GivenUnsupportedContainer_WhenGenerated_ThenShapeDiagnosticIsReported(string parent)
    {
        var run = UnionGeneratorHarness.Run("using ResulTus.Union;\n" + parent + """
             {
                [Union] public partial class Choice { public record A; public record B; }
            }
            [Union] public partial class Valid { public record A; public record B; }
            """);

        run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTUNION002");
        run.Sources.Should().ContainSingle().Which.HintName.Should().Be("Valid.g.cs");
    }

    /// <summary>Shadowed generic names across type levels are rejected instead of emitting the wrong qualification.</summary>
    [Fact]
    public void GivenShadowedTypeParameters_WhenGenerated_ThenShapeDiagnosticIsReported()
    {
        var run = UnionGeneratorHarness.Run("""
            using ResulTus.Union;
            public partial class Outer<T>
            {
                [Union] public partial class Choice<T> { public record A; public record B; }
            }
            """);

        run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTUNION002");
        run.Sources.Should().BeEmpty();
    }

    private static object? RunProbe(GeneratorRun run, string typeName)
        => run.Emit().GetType(typeName)!.GetMethod("Run")!.Invoke(null, null);
}
