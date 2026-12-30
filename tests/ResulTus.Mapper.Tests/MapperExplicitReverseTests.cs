// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>Explicit forward and reverse declarations do not imply an automatic inverse.</summary>
public class MapperExplicitReverseTests
{
    private const string Source = """
        using ResulTus.Mapper;

        namespace Sample;

        public readonly record struct CustomerNumber(int Value);

        public sealed class Customer
        {
            public CustomerNumber Number { get; init; }
            public string FullName { get; init; } = "";
            public string? Note { get; init; }
            public string Local { get; init; } = "default";
        }

        public sealed record CustomerDto(int Id, string Name, string? Note);

        [Mapper, MapStrictSource(true), MapStrictTarget(true)]
        public partial class CustomerMapper
        {
            [MapProperty("Number", "Id"), MapProperty("FullName", "Name")]
            [MapIgnoreSource("Local")]
            public partial CustomerDto ToDto(Customer source);

            [MapProperty("Id", "Number"), MapProperty("Name", "FullName")]
            [MapIgnoreTarget("Local")]
            public partial Customer ToCustomer(CustomerDto source);

            [MapConverter]
            private static int Encode(CustomerNumber value) => value.Value;

            [MapConverter]
            private static CustomerNumber Decode(int value) => new(value);
        }

        public static class Probe
        {
            public static string RoundTrip(int id, string? note)
            {
                var mapper = new CustomerMapper();
                var input = new Customer { Number = new(id), FullName = "Ann", Note = note, Local = "original" };
                var dto = mapper.ToDto(input);
                var restored = mapper.ToCustomer(dto);
                return string.Join("|", dto.Id, dto.Name, dto.Note ?? "<null>",
                    restored.Number.Value, restored.FullName, restored.Note ?? "<null>", restored.Local);
            }
        }
        """;

    /// <summary>GIVEN independent mapping declarations and explicit converters WHEN round-tripped THEN represented values are preserved, while an excluded member is not inferred.</summary>
    [Theory]
    [InlineData(0, null)]
    [InlineData(int.MinValue, "memo")]
    [InlineData(int.MaxValue, "")]
    public void ExplicitPair_ShouldRoundTripRepresentedValuesButNotExcludedMember(int id, string? note)
    {
        var run = MapperGeneratorHarness.Run(Source);

        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("Encode(source.Number)").And.Contain("Decode(source.Id)");
        var assembly = run.Emit();
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "RoundTrip", id, note)
            .Should().Be(string.Join("|", id, "Ann", note ?? "<null>", id, "Ann", note ?? "<null>", "default"));
    }

    /// <summary>GIVEN a root member omitted without an explicit decision WHEN the forward method is generated THEN strict source coverage diagnoses that omission.</summary>
    [Fact]
    public void ExplicitPair_WithoutSourceExclusion_ShouldReportResultMap009()
    {
        var run = MapperGeneratorHarness.Run(Source.Replace("[MapIgnoreSource(\"Local\")]", "", StringComparison.Ordinal));

        run.Diagnostics.Should().ContainSingle(diagnostic =>
            diagnostic.Id == "RESULTMAP009" && diagnostic.GetMessage().Contains("Local"));
    }

    /// <summary>GIVEN two reverse conversion helpers for the same type pair WHEN generated THEN the ordinary converter diagnostic reports ambiguity.</summary>
    [Fact]
    public void ExplicitPair_WithAmbiguousReverseConverter_ShouldReportResultMap006()
    {
        var run = MapperGeneratorHarness.Run(Source.Replace(
            "private static CustomerNumber Decode(int value) => new(value);",
            """
            private static CustomerNumber Decode(int value) => new(value);

            [MapConverter]
            private static CustomerNumber OtherDecode(int value) => new(value);
            """, StringComparison.Ordinal));

        run.Diagnostics.Should().Contain(diagnostic => diagnostic.Id == "RESULTMAP006");
    }
}
