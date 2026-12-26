// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;

namespace ResulTus.Mapper.Tests;

/// <summary>Strict source coverage accounts for actual root member use without changing legacy mappings.</summary>
public class MapperStrictSourceTests
{
    private const string Pair =
        "using ResulTus.Mapper; namespace Sample; "
        + "public sealed class S { public int Id { get; set; } public int Local { get; set; } } "
        + "public sealed class T { public int Id { get; set; } } ";

    /// <summary>GIVEN source coverage enabled at either scope WHEN a source member is dropped THEN it is diagnosed.</summary>
    [Theory]
    [InlineData("[MapStrictSource(true)]", "")]
    [InlineData("", "[MapStrictSource(true)]")]
    [InlineData("[MapStrictSource(false)]", "[MapStrictSource(true)]")]
    public void StrictSource_ShouldReportAnUnconsumedRoot(string mapperPolicy, string methodPolicy)
    {
        var run = MapperGeneratorHarness.Run(Pair + "[Mapper] " + mapperPolicy
            + " public partial class M { " + methodPolicy + " public partial T Map(S source); }");

        var diagnostic = run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP009").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("Local").And.Contain("MapIgnoreSource");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN default policy, a method override or an explicit source exclusion THEN mapping compiles.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("[MapStrictSource(true)]", "[MapStrictSource(false)]")]
    [InlineData("[MapStrictSource(true)]", "[MapIgnoreSource(\"Local\")]")]
    public void LegacyOverrideOrIgnore_ShouldCompile(string mapperPolicy, string methodPolicy)
    {
        var run = MapperGeneratorHarness.Run(Pair + "[Mapper] " + mapperPolicy
            + " public partial class M { " + methodPolicy + " public partial T Map(S source); }");

        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.Text.Should().NotContain(".Local");
    }

    /// <summary>GIVEN all supported object mapping forms WHEN a root is omitted THEN each reports the same diagnostic.</summary>
    [Theory]
    [InlineData("public partial T Map(S source);")]
    [InlineData("public partial void Map(S source, T target);")]
    [InlineData("public partial System.Linq.Expressions.Expression<System.Func<S,T>> Map();")]
    public void StrictSource_ShouldApplyToAllSupportedObjectMappingForms(string method)
    {
        var run = MapperGeneratorHarness.Run(Pair + "[Mapper, MapStrictSource(true)] public partial class M { " + method + " }");
        run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMAP009");

        var accepted = MapperGeneratorHarness.Run(Pair
            + "[Mapper, MapStrictSource(true)] public partial class M { [MapIgnoreSource(\"Local\")] " + method + " }");
        accepted.Diagnostics.Should().BeEmpty();
        accepted.ShouldCompile();
    }

    /// <summary>GIVEN mapped constructor, target property/field, explicit and flattened paths and a condition THEN every used root counts.</summary>
    [Fact]
    public void StrictSource_ShouldRecognizeActualConsumedRootMembers()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus.Mapper;
            namespace Sample;
            public class Base { public int Id { get; set; } public int Field; }
            public sealed class Address { public string City { get; set; } = ""; public int UnusedChild { get; set; } }
            public sealed class Contact { public string Email { get; set; } = ""; }
            public sealed class S : Base
            {
                public Address Address { get; set; } = new();
                public Contact Contact { get; set; } = new();
                public bool Enabled { get; set; }
                public int Value { get; set; }
                public static int NotAnInstanceMember => 0;
                public int this[int index] => index;
            }
            public sealed record T(int Id)
            {
                public int Field;
                public string AddressCity { get; set; } = "";
                public string? Email { get; set; }
                public int Value { get; set; }
            }
            [Mapper, MapStrictSource(true)] public partial class M
            {
                [MapProperty("Contact.Email", "Email"), MapCondition("Value", "Enabled")]
                public partial T Map(S source);
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.Text.Should().Contain("source.Id").And.Contain("source.Field").And.Contain("source.Address.City")
            .And.Contain("source.Contact.Email").And.Contain("source.Enabled");
    }

    /// <summary>GIVEN a target exclusion WHEN its corresponding source is otherwise unused THEN a separate source decision is required.</summary>
    [Fact]
    public void StrictSourceAndTarget_ShouldRequireSeparateExplicitExclusions()
    {
        const string types = "using ResulTus.Mapper; namespace Sample; "
            + "public sealed class S { public int Id { get; set; } public int Secret { get; set; } } "
            + "public sealed class T { public int Id { get; set; } public int Secret { get; set; } } ";
        const string mapper = "[Mapper, MapStrictSource(true), MapStrictTarget(true)] public partial class M { ";
        var run = MapperGeneratorHarness.Run(types + mapper
            + "[MapIgnoreTarget(\"Secret\")] public partial T Map(S source); }");
        run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMAP009");

        var accepted = MapperGeneratorHarness.Run(types + mapper
            + "[MapIgnoreTarget(\"Secret\"), MapIgnoreSource(\"Secret\")] public partial T Map(S source); }");
        accepted.Diagnostics.Should().BeEmpty();
        accepted.ShouldCompile();
    }

    /// <summary>GIVEN a condition on an assignment suppressed by a legacy source exclusion THEN it does not count as consumed.</summary>
    [Fact]
    public void StrictSource_ShouldNotAccountForNonEmittedCondition()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class S { public int Id { get; set; } public bool Enabled { get; set; } }
            public sealed class T { public int Id { get; set; } }
            [Mapper, MapStrictSource(true)] public partial class M
            {
                [MapIgnoreSource("Id"), MapCondition("Id", "Enabled")]
                public partial T Map(S source);
            }
            """);

        run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMAP009" && d.GetMessage().Contains("Enabled"));
    }

    /// <summary>GIVEN several dropped members THEN errors are ordered ordinally and do not leak to other mappers.</summary>
    [Fact]
    public void StrictSource_ShouldReportDeterministicallyAndRemainIsolated()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class S { public int Z { get; set; } public int Id { get; set; } public int A { get; set; } }
            public sealed class T { public int Id { get; set; } }
            [Mapper, MapStrictSource(true)] public partial class Strict { public partial T Map(S source); }
            [Mapper] public partial class Legacy { public partial T Map(S source); }
            """);

        run.Diagnostics.Should().HaveCount(2);
        run.Diagnostics[0].Id.Should().Be("RESULTMAP009");
        run.Diagnostics[0].GetMessage().Should().Contain("'A'");
        run.Diagnostics[1].Id.Should().Be("RESULTMAP009");
        run.Diagnostics[1].GetMessage().Should().Contain("'Z'");
        run.Sources.Should().ContainSingle().Which.Text.Should().Contain("partial class Legacy");
    }
}
