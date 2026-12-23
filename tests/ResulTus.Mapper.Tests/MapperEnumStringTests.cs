// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>Tests for built-in enum/string conversions including nullable variants.</summary>
public class MapperEnumStringTests
{
    private const string Source = """
        using System.Collections.Generic;
        using ResulTus.Mapper;

        namespace Sample;

        public enum Status { Pending, Done }

        public sealed class StatusSource
        {
            public Status State { get; set; }
            public Status? OptionalState { get; set; }
            public string StateText { get; set; } = "";
            public string? OptionalText { get; set; }
            public List<Status> History { get; set; } = [];
        }

        public sealed class StatusDto
        {
            public string State { get; set; } = "";
            public string? OptionalState { get; set; }
            public Status Parsed { get; set; }
            public Status? OptionalParsed { get; set; }
            public Status FromNullableText { get; set; }
            public string[] History { get; set; } = [];
        }

        [Mapper]
        public partial class StatusMapper
        {
            [MapProperty("StateText", "Parsed")]
            [MapProperty("OptionalText", "OptionalParsed")]
            [MapProperty("OptionalText", "FromNullableText")]
            public partial StatusDto ToDto(StatusSource source);
        }

        public static class Probe
        {
            public static string Present()
            {
                var dto = new StatusMapper().ToDto(new StatusSource
                {
                    State = Status.Done,
                    OptionalState = Status.Pending,
                    StateText = "Done",
                    OptionalText = "Pending",
                    History = [Status.Pending, Status.Done],
                });
                return string.Join("|",
                    dto.State, dto.OptionalState ?? "null", dto.Parsed,
                    dto.OptionalParsed?.ToString() ?? "null", dto.FromNullableText,
                    string.Join(",", dto.History));
            }

            public static string Nulls()
            {
                var dto = new StatusMapper().ToDto(new StatusSource
                {
                    State = Status.Pending,
                    OptionalState = null,
                    StateText = "Pending",
                    OptionalText = null,
                    History = [],
                });
                return string.Join("|",
                    dto.OptionalState ?? "null",
                    dto.OptionalParsed?.ToString() ?? "null",
                    dto.FromNullableText);
            }
        }
        """;

    /// <summary>
    /// GIVEN enums, nullable enums, strings and nullable strings
    /// WHEN mapping in both directions
    /// THEN values MUST convert through name formatting/parsing, including collection elements and
    /// null preservation.
    /// </summary>
    [Fact]
    public void EnumAndString_ShouldConvertInBothDirections()
    {
        var run = MapperGeneratorHarness.Run(Source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Present")
            .Should().Be("Done|Pending|Done|Pending|Pending|Pending,Done");
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Nulls")
            .Should().Be("null|null|Pending");
    }

    /// <summary>
    /// GIVEN enum/string mapping
    /// WHEN the generator emits code
    /// THEN it MUST use Parse and ToString without reflection, delegates or LINQ.
    /// </summary>
    [Fact]
    public void GeneratedEnumMapping_ShouldBeReflectionFree()
    {
        var run = MapperGeneratorHarness.Run(Source);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();

        var text = run.Text;
        text.Should().Contain("ToString()")
            .And.Contain("System.Enum.Parse")
            .And.NotContain("System.Reflection")
            .And.NotContain("Activator")
            .And.NotContain("typeof(")
            .And.NotContain("System.Linq");
    }

    /// <summary>
    /// GIVEN an enum source and a non-enum target type
    /// WHEN mapping is requested
    /// THEN RESULTMAP004 is reported.
    /// </summary>
    [Fact]
    public void EnumToUnsupportedTarget_ShouldReportResultMap004()
    {
        const string source = """
            using ResulTus.Mapper;
            namespace Sample;
            public enum Color { Red }
            public sealed class S { public Color Color { get; set; } }
            public sealed class T { public System.DateTime Color { get; set; } }
            [Mapper]
            public partial class Bad
            {
                public partial T Map(S source);
            }
            """;

        var run = MapperGeneratorHarness.Run(source);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP004");
        run.Sources.Should().BeEmpty();
    }
}
