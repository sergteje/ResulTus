// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;

namespace ResulTus.Mapper.Tests;

/// <summary>The generator's compile-time diagnostics for invalid mapper declarations and configurations.</summary>
public class MapperDiagnosticTests
{
    private const string Using = "using ResulTus.Mapper;\nnamespace Sample;\n";

    private const string PairTypes =
        "public sealed class S { public int Id { get; set; } public string Name { get; set; } = \"\"; }\n"
        + "public sealed class T { public int Id { get; set; } public string Name { get; set; } = \"\"; }\n";

    /// <summary>GIVEN static, generic, nested, record or non-partial mappers THEN RESULTMAP001 is reported.</summary>
    [Theory]
    [InlineData("[Mapper] public sealed class Bad { }")]
    [InlineData("[Mapper] public static partial class Bad { }")]
    [InlineData("[Mapper] public partial class Bad<T> { }")]
    [InlineData("public class Outer { [Mapper] public partial class Bad { } }")]
    [InlineData("[Mapper] public partial record Bad;")]
    [InlineData("[Mapper] file partial class Bad { }")]
    public void UnsupportedMapperShape_ShouldReportResultMap001(string declaration)
    {
        var run = MapperGeneratorHarness.Run(Using + declaration);

        AssertDiagnostic(run, "RESULTMAP001");
    }

    /// <summary>GIVEN partial methods with invalid mapping signatures THEN RESULTMAP002 is reported.</summary>
    [Theory]
    [InlineData("public partial string Map(int a, int b);")]
    [InlineData("public partial void Map(S source);")]
    [InlineData("public static partial string Map(S source);")]
    [InlineData("public partial string Map<TValue>(S source);")]
    [InlineData("private partial string Map(S source);")]
    [InlineData("public partial T Map(ref S source);")]
    [InlineData("public partial string Map();")]
    [InlineData("public partial int Map(int? source);")]
    public void UnsupportedMappingMethod_ShouldReportResultMap002(string method)
    {
        var run = MapperGeneratorHarness.Run(
            Using + PairTypes + "[Mapper] public partial class Bad { " + method + " }");

        AssertDiagnostic(run, "RESULTMAP002");
    }

    /// <summary>GIVEN invalid mapping configuration attributes THEN RESULTMAP003 is reported.</summary>
    [Theory]
    [InlineData("[MapProperty(\"Missing\", \"Id\")]")]
    [InlineData("[MapProperty(\"Id\", \"Missing\")]")]
    [InlineData("[MapProperty(\"Id\", \"Name\")] [MapProperty(\"Name\", \"Name\")]")]
    [InlineData("[MapIgnoreSource(\"Name\")] [MapProperty(\"Name\", \"Name\")]")]
    [InlineData("[MapIgnoreTarget(\"Name\")] [MapProperty(\"Name\", \"Name\")]")]
    [InlineData("[MapIgnoreSource(\"Missing\")]")]
    [InlineData("[MapIgnoreTarget(\"Missing\")]")]
    [InlineData("[MapCondition(\"Name\", \"Missing\")]")]
    public void InvalidConfiguration_ShouldReportResultMap003(string attributes)
    {
        var source = Using
            + "public sealed class S { public int Id { get; set; } public string Name { get; set; } = \"\"; public bool Flag { get; set; } }\n"
            + "public sealed class T { public int Id { get; set; } public string Name { get; set; } = \"\"; }\n"
            + "[Mapper] public partial class Bad { " + attributes
            + " public partial T Map(S source); }";

        var run = MapperGeneratorHarness.Run(source);

        AssertDiagnostic(run, "RESULTMAP003");
    }

    /// <summary>GIVEN a read-only target, a conditional constructor parameter or a non-bool condition THEN RESULTMAP003 is reported.</summary>
    [Theory]
    [InlineData("public sealed class S { public string Name { get; set; } = \"\"; } public sealed class T { public string Name => \"\"; } [Mapper] public partial class Bad { [MapProperty(\"Name\", \"Name\")] public partial T Map(S source); }")]
    [InlineData("public sealed class S { public string Name { get; set; } = \"\"; public bool Flag { get; set; } } public sealed record T(string Name); [Mapper] public partial class Bad { [MapIgnoreTarget(\"Name\")] public partial T Map(S source); }")]
    [InlineData("public sealed class S { public string Name { get; set; } = \"\"; public bool Flag { get; set; } } public sealed record T(string Name); [Mapper] public partial class Bad { [MapCondition(\"Name\", \"Flag\")] public partial T Map(S source); }")]
    [InlineData("public sealed class S { public string Name { get; set; } = \"\"; public int Flag { get; set; } } public sealed class T { public string Name { get; set; } = \"\"; } [Mapper] public partial class Bad { [MapCondition(\"Name\", \"Flag\")] public partial T Map(S source); }")]
    [InlineData("public sealed class S { public string Name { get; set; } = \"\"; public bool Flag { get; set; } public bool Other { get; set; } } public sealed class T { public string Name { get; set; } = \"\"; } [Mapper] public partial class Bad { [MapCondition(\"Name\", \"Flag\")] [MapCondition(\"Name\", \"Other\")] public partial T Map(S source); }")]
    [InlineData("public sealed class S { public string Name { get; set; } = \"\"; public bool Flag { get; set; } } public sealed class T { public string Name { get; set; } = \"\"; } [Mapper] public partial class Bad { [MapIgnoreTarget(\"Name\")] [MapCondition(\"Name\", \"Flag\")] public partial T Map(S source); }")]
    public void InvalidConfigurationShapes_ShouldReportResultMap003(string declaration)
    {
        var run = MapperGeneratorHarness.Run(Using + declaration);

        AssertDiagnostic(run, "RESULTMAP003");
    }

    /// <summary>GIVEN unsupported member conversions THEN RESULTMAP004 is reported.</summary>
    [Theory]
    [InlineData("public sealed class S { public int Code { get; set; } } public sealed class T { public System.Guid Code { get; set; } } [Mapper] public partial class Bad { public partial T Map(S source); }")]
    [InlineData("public enum Color { Red } public sealed class S { public Color Color { get; set; } } public sealed class T { public System.DateTime Color { get; set; } } [Mapper] public partial class Bad { public partial T Map(S source); }")]
    [InlineData("public sealed class S { public System.Collections.Generic.List<int> Values { get; set; } = []; } public sealed class T { public System.Collections.Generic.Queue<int> Values { get; set; } = new(); } [Mapper] public partial class Bad { public partial T Map(S source); }")]
    [InlineData("public sealed class S { public int Values { get; set; } } public sealed class T { public System.Collections.Generic.List<int> Values { get; set; } = []; } [Mapper] public partial class Bad { public partial T Map(S source); }")]
    [InlineData("[Mapper] public partial class Bad { public partial System.Guid Map(int source); }")]
    public void UnsupportedConversion_ShouldReportResultMap004(string declaration)
    {
        var run = MapperGeneratorHarness.Run(Using + declaration);

        AssertDiagnostic(run, "RESULTMAP004");
    }

    /// <summary>GIVEN unmapped target members or an unusable target constructor THEN RESULTMAP005 is reported.</summary>
    [Theory]
    [InlineData("public sealed class S { public int Id { get; set; } } public sealed class T { public int Id { get; set; } public string Name { get; set; } = \"\"; } [Mapper] public partial class Bad { public partial T Map(S source); }")]
    [InlineData("public sealed class S { public int Id { get; set; } } public sealed record T(int Id, string Name); [Mapper] public partial class Bad { public partial T Map(S source); }")]
    [InlineData("public sealed class S { public int Id { get; set; } } public sealed class T { private T() { } public int Id { get; set; } } [Mapper] public partial class Bad { public partial T Map(S source); }")]
    public void UnmappableTarget_ShouldReportResultMap005(string declaration)
    {
        var run = MapperGeneratorHarness.Run(Using + declaration);

        AssertDiagnostic(run, "RESULTMAP005");
    }

    /// <summary>GIVEN malformed or ambiguous converters THEN RESULTMAP006 is reported.</summary>
    [Theory]
    [InlineData("[MapConverter] private static TValue Identity<TValue>(TValue value) => value;")]
    [InlineData("[MapConverter] private static int Convert(int a, int b) => a + b;")]
    [InlineData("[MapConverter] private static void Convert(int value) { }")]
    [InlineData("[MapConverter] private static int First(int value) => value; [MapConverter] private static int Second(int value) => value;")]
    public void InvalidConverter_ShouldReportResultMap006(string converters)
    {
        var source = Using
            + "public sealed class S { public int Value { get; set; } }\n"
            + "public sealed class T { public int Value { get; set; } }\n"
            + "[Mapper] public partial class Bad { " + converters
            + " public partial T Map(S source); }";

        var run = MapperGeneratorHarness.Run(source);

        AssertDiagnostic(run, "RESULTMAP006");
    }

    private static void AssertDiagnostic(GeneratorRun run, string id, string? fragment = null)
    {
        var diagnostic = run.Diagnostics.Should().Contain(d => d.Id == id).Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        if (fragment is not null)
        {
            diagnostic.GetMessage().Should().Contain(fragment);
        }

        run.Sources.Should().BeEmpty();
    }
}
