// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;

namespace ResulTus.Union.Tests;

/// <summary>The generator's compile-time diagnostics for invalid <c>[Union]</c> shapes.</summary>
public class UnionDiagnosticTests
{
    /// <summary>GIVEN a union without partial WHEN generated THEN RESULTUNION001 is reported.</summary>
    [Fact]
    public void NonPartialUnion_ShouldReportResultUnion001()
    {
        const string source = """
            using ResulTus.Union;

            namespace Sample;

            [Union]
            public record Shape
            {
                public sealed record Circle(int Radius);
                public sealed record Square(int Side);
            }
            """;

        var run = UnionGeneratorHarness.Run(source);

        var diagnostic = run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTUNION001").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("Shape");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN an unsupported union shape WHEN generated THEN RESULTUNION002 is reported.</summary>
    [Theory]
    [InlineData("public partial struct Shape { public struct A { } public struct B { } }")]
    [InlineData("public partial record Shape<T> where T : allows ref struct { public sealed record A(int X); public sealed record B(int X); }")]
    [InlineData("public partial record Shape<Match> { public sealed record A(int X); public sealed record B(int X); }")]
    [InlineData("public static partial class Shape { public sealed record A(int X); public sealed record B(int X); }")]
    public void UnsupportedShape_ShouldReportResultUnion002(string declaration)
    {
        var source = "using ResulTus.Union;\nnamespace Sample;\n[Union]\n" + declaration;

        var run = UnionGeneratorHarness.Run(source);

        var diagnostic = run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTUNION002").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN a union with fewer than two variants WHEN generated THEN RESULTUNION003 is reported.</summary>
    [Fact]
    public void UnionWithTooFewVariants_ShouldReportResultUnion003()
    {
        const string source = """
            using ResulTus.Union;

            namespace Sample;

            [Union]
            public partial record Shape
            {
                public sealed record Only(int Radius);
            }
            """;

        var run = UnionGeneratorHarness.Run(source);

        var diagnostic = run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTUNION003").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("Shape");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN a union with no nested types WHEN generated THEN RESULTUNION003 is reported.</summary>
    [Fact]
    public void UnionWithNoVariants_ShouldReportResultUnion003()
    {
        const string source = """
            using ResulTus.Union;

            namespace Sample;

            [Union]
            public partial record Empty
            {
            }
            """;

        var run = UnionGeneratorHarness.Run(source);

        run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTUNION003");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN a static or generic nested type WHEN generated THEN RESULTUNION004 is reported.</summary>
    [Theory]
    [InlineData("private sealed record A(int X); public sealed record B(int X);")]
    [InlineData("public interface A { } public sealed record B(int X);")]
    [InlineData("public ref struct A { } public sealed record B(int X);")]
    [InlineData("public sealed record A : Shape; public sealed record B(int X);")]
    [InlineData("public static class A { } public sealed record B(int X);")]
    [InlineData("public sealed record Box<T>(T Value); public sealed record B(int X);")]
    public void InvalidVariant_ShouldReportResultUnion004(string variants)
    {
        var source = "using ResulTus.Union;\nnamespace Sample;\n[Union]\npublic partial record Shape { " + variants + " }";

        var run = UnionGeneratorHarness.Run(source);

        var diagnostic = run.Diagnostics.Should().Contain(d => d.Id == "RESULTUNION004").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        run.Sources.Should().BeEmpty();
    }

    /// <summary>Unsupported constructors and abstract types cannot poison generation of valid unions.</summary>
    [Theory]
    [InlineData("public abstract partial class Shape { public record A; public record B; }")]
    [InlineData("public partial record Shape(string Name) { public record A; public record B; }")]
    [InlineData("public partial class Shape(int value) { public int Value => value; public record A; public record B; }")]
    [InlineData("public partial class Shape { public record A; public record B; } public partial class Shape(int value) { public int Value => value; }")]
    public void UnsupportedConstructorOrAbstractShape_ShouldReportResultUnion002(string declaration)
    {
        var source = "using ResulTus.Union;\nnamespace Sample;\n[Union]\n" + declaration
            + "\n[Union] public partial class Valid { public record A; public record B; }";
        var run = UnionGeneratorHarness.Run(source);

        var diagnostic = run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTUNION002").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("Shape");
        run.Diagnostics.Should().NotContain(d => d.Id == "CS8785");
        run.Sources.Should().ContainSingle().Which.HintName.Should().Be("Sample.Valid.g.cs");
        // The rejected declaration should not introduce additional compiler errors.
        run.ShouldCompile();
    }

    /// <summary>A union under a nonpartial container must not be emitted as an unrelated top-level type.</summary>
    [Fact]
    public void NestedUnionUnderNonPartialContainer_ShouldReportShapeDiagnostic()
    {
        var run = UnionGeneratorHarness.Run("""
            using ResulTus.Union;
            public class Outer
            {
                [Union]
                public partial class Shape
                {
                    public record A;
                    public record B;
                }
            }
            """);
        run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTUNION002");
        run.Sources.Should().BeEmpty();
    }
}
