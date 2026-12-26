// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;

namespace ResulTus.Mapper.Tests;

/// <summary>Strict target coverage is explicit and method policy wins over mapper policy.</summary>
public class MapperStrictTargetTests
{
    private const string Pair =
        "using ResulTus.Mapper; namespace Sample; "
        + "public sealed class S { public int Id { get; set; } public int Secret { get; set; } } "
        + "public sealed class T { public int Id { get; set; } public int Secret { get; set; } } ";

    /// <summary>GIVEN strict coverage WHEN a source exclusion leaves a target implicit THEN a targeted error is reported.</summary>
    [Theory]
    [InlineData("[MapStrictTarget(true)]", "")]
    [InlineData("", "[MapStrictTarget(true)]")]
    [InlineData("[MapStrictTarget(false)]", "[MapStrictTarget(true)]")]
    public void StrictPolicy_ShouldRejectImplicitTargetOmission(string mapperPolicy, string methodPolicy)
    {
        var run = MapperGeneratorHarness.Run(Pair + "[Mapper] " + mapperPolicy
            + " public partial class M { " + methodPolicy
            + " [MapIgnoreSource(\"Secret\")] public partial T Map(S source); }");

        var diagnostic = run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP005").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("Secret").And.Contain("MapIgnoreTarget");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN legacy behavior or an explicit target exclusion THEN generated code leaves the target unchanged.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("[MapStrictTarget(true)]", "[MapStrictTarget(false)]")]
    [InlineData("[MapStrictTarget(true)]", "[MapIgnoreTarget(\"Secret\")]")]
    public void ExplicitOptOutOrTargetIgnore_ShouldCompile(string mapperPolicy, string methodPolicy)
    {
        var run = MapperGeneratorHarness.Run(Pair + "[Mapper] " + mapperPolicy
            + " public partial class M { " + methodPolicy
            + " [MapIgnoreSource(\"Secret\")] public partial T Map(S source); }");

        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.Text.Should().NotContain("Secret =");
    }

    /// <summary>GIVEN two mappers in one compilation THEN policy does not leak between them.</summary>
    [Fact]
    public void StrictPolicy_ShouldNotLeakAcrossMappers()
    {
        var run = MapperGeneratorHarness.Run(Pair
            + "[Mapper, MapStrictTarget(true)] public partial class Strict { "
            + "[MapIgnoreSource(\"Secret\")] public partial T Map(S source); } "
            + "[Mapper] public partial class Legacy { "
            + "[MapIgnoreSource(\"Secret\")] public partial T Map(S source); }");
        run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMAP005");
        run.Sources.Should().ContainSingle().Which.Text.Should().Contain("partial class Legacy");
    }

    /// <summary>GIVEN update and projection mappings THEN strict coverage uses the same member resolution.</summary>
    [Fact]
    public void StrictPolicy_ShouldApplyToUpdateAndProjection()
    {
        var update = MapperGeneratorHarness.Run(Pair
            + "[Mapper, MapStrictTarget(true)] public partial class M { "
            + "[MapIgnoreSource(\"Secret\")] public partial void Map(S source, T target); }");
        update.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP005");

        var projection = MapperGeneratorHarness.Run(Pair
            + "[Mapper, MapStrictTarget(true)] public partial class M { "
            + "[MapIgnoreSource(\"Secret\")] public partial System.Linq.Expressions.Expression<System.Func<S,T>> Map(); }");
        projection.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP005");
    }

    /// <summary>GIVEN a constructor mapping and a required mapped member THEN strict mapping compiles.</summary>
    [Fact]
    public void StrictPolicy_ShouldAcceptConstructorMappingAndMappedRequiredMembers()
    {
        var run = MapperGeneratorHarness.Run(
            "using ResulTus.Mapper; namespace Sample; "
            + "public sealed class S { public int Id { get; set; } public int Extra { get; set; } } "
            + "public sealed record T(int Id) { public required int Extra { get; init; } } "
            + "[Mapper, MapStrictTarget(true)] public partial class M { public partial T Map(S source); }");
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
    }

    /// <summary>GIVEN an ignored required member without constructor initialization THEN a targeted error is reported.</summary>
    [Fact]
    public void StrictPolicy_ShouldDiagnoseIgnoredRequiredMember()
    {
        var run = MapperGeneratorHarness.Run(
            "using ResulTus.Mapper; namespace Sample; "
            + "public sealed class S { public int Id { get; set; } } "
            + "public sealed class T { public int Id { get; set; } public required int Extra { get; init; } } "
            + "[Mapper, MapStrictTarget(true)] public partial class M { "
            + "[MapIgnoreTarget(\"Extra\")] public partial T Map(S source); }");
        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP005" && d.GetMessage().Contains("required"));
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN a constructor that sets required members THEN an explicit target ignore is valid.</summary>
    [Fact]
    public void StrictPolicy_ShouldAllowExplicitIgnoreOfConstructorInitializedRequiredMember()
    {
        var run = MapperGeneratorHarness.Run(
            "using ResulTus.Mapper; namespace Sample; "
            + "public sealed class S { public int Id { get; set; } } "
            + "public sealed class T { [System.Diagnostics.CodeAnalysis.SetsRequiredMembers] public T() { Extra = 5; } "
            + "public int Id { get; set; } public required int Extra { get; init; } } "
            + "[Mapper, MapStrictTarget(true)] public partial class M { "
            + "[MapIgnoreTarget(\"Extra\")] public partial T Map(S source); }");
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
    }

    /// <summary>GIVEN a constructor parameter matching a required property WHEN strict mapping cannot prove initialization THEN report the targeted error.</summary>
    [Fact]
    public void StrictPolicy_ShouldDiagnoseRequiredMemberMatchedByUnannotatedConstructor()
    {
        var run = MapperGeneratorHarness.Run(
            "using ResulTus.Mapper; namespace Sample; "
            + "public sealed class S { public int Id { get; set; } } "
            + "public sealed class T { public T(int Id) { this.Id = Id; } public required int Id { get; init; } } "
            + "[Mapper, MapStrictTarget(true)] public partial class M { public partial T Map(S source); }");
        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP005"
            && d.GetMessage().Contains("Id") && d.GetMessage().Contains("SetsRequiredMembers"));
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN a matching constructor parameter and required-member annotation THEN strict constructor mapping compiles.</summary>
    [Fact]
    public void StrictPolicy_ShouldAllowRequiredMemberMatchedByAnnotatedConstructor()
    {
        var run = MapperGeneratorHarness.Run(
            "using ResulTus.Mapper; namespace Sample; "
            + "public sealed class S { public int Id { get; set; } } "
            + "public sealed class T { [System.Diagnostics.CodeAnalysis.SetsRequiredMembers] public T(int Id) { this.Id = Id; } "
            + "public required int Id { get; init; } } "
            + "[Mapper, MapStrictTarget(true)] public partial class M { public partial T Map(S source); }");
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
    }
}
