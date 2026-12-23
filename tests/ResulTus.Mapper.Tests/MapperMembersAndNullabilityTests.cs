// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>Tests for public field mapping, init/required targets and nullable top-level sources.</summary>
public class MapperMembersAndNullabilityTests
{
    private const string MemberSource = """
        using ResulTus.Mapper;

        namespace Sample;

        public class BaseEntity
        {
            public int Id;
        }

        public sealed class FieldEntity : BaseEntity
        {
            public string Name = "";
            public string? Note;
            public AddressData Address = new();
            public bool IncludeNote;
            public string Secret = "hidden";
        }

        public sealed class AddressData
        {
            public string City = "";
        }

        public sealed class FieldDto
        {
            public int Id;
            public string Name = "";
            public string? Note;
            public string AddressCity = "";
            public string? Label { get; init; }
            public required string RequiredName { get; init; }
        }

        public sealed class NullableRoot
        {
            public string Value { get; set; } = "";
        }

        public sealed class NullableRootDto
        {
            public string Value { get; set; } = "";
        }

        [Mapper]
        public partial class FieldMapper
        {
            [MapCondition("Note", "IncludeNote")]
            [MapProperty("Name", "RequiredName")]
            [MapIgnoreSource("Secret")]
            [MapIgnoreTarget("Label")]
            public partial FieldDto ToDto(FieldEntity source);

            [MapProperty("Address.City", "AddressCity")]
            [MapProperty("Name", "Label")]
            [MapProperty("Name", "RequiredName")]
            public partial FieldDto ToExplicit(FieldEntity source);

            public partial NullableRootDto? ToNullable(NullableRoot? source);
            public partial NullableRootDto ToRequired(NullableRoot? source);
        }

        public static class Probe
        {
            public static string Fields()
            {
                var dto = new FieldMapper().ToDto(new FieldEntity
                {
                    Id = 7,
                    Name = "Ann",
                    Note = "visible",
                    IncludeNote = true,
                    Address = new AddressData { City = "Madrid" },
                });
                var explicitDto = new FieldMapper().ToExplicit(new FieldEntity
                {
                    Id = 8,
                    Name = "Bob",
                    Address = new AddressData { City = "Paris" },
                });
                return string.Join("|",
                    dto.Id, dto.Name, dto.Note ?? "null", dto.AddressCity, dto.RequiredName,
                    explicitDto.Label ?? "null", explicitDto.AddressCity);
            }

            public static string ConditionalFalse()
            {
                var dto = new FieldMapper().ToDto(new FieldEntity
                {
                    Id = 9,
                    Name = "Cid",
                    Note = "hidden",
                    IncludeNote = false,
                    Address = new AddressData { City = "Rome" },
                });
                return $"{dto.Note ?? "null"}|{dto.RequiredName}";
            }

            public static string NullableSource(bool present)
            {
                var dto = new FieldMapper().ToNullable(
                    present ? new NullableRoot { Value = "v" } : null);
                return dto is null ? "null" : dto.Value;
            }

            public static string NullableToRequired()
            {
                try
                {
                    _ = new FieldMapper().ToRequired(null);
                    return "no-throw";
                }
                catch (System.ArgumentNullException)
                {
                    return "argument-null";
                }
            }
        }
        """;

    /// <summary>
    /// GIVEN public fields on source and target, inherited fields, init/required members and
    /// field-based flattening/conditions/paths
    /// WHEN mapping runs
    /// THEN every mapped member MUST be populated and required/init members MUST compile and map.
    /// </summary>
    [Fact]
    public void FieldsAndRequiredMembers_ShouldMapIncludingInheritanceAndFlattening()
    {
        var run = MapperGeneratorHarness.Run(MemberSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Fields")
            .Should().Be("7|Ann|visible|Madrid|Ann|Bob|Paris");
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "ConditionalFalse")
            .Should().Be("null|Cid");
    }

    /// <summary>
    /// GIVEN nullable and non-nullable target mapping methods from a nullable source
    /// WHEN the source is null
    /// THEN the nullable target MUST return null and the non-nullable target MUST throw
    /// ArgumentNullException.
    /// </summary>
    [Fact]
    public void NullableSource_ShouldPropagateNullOnlyToNullableTargets()
    {
        var run = MapperGeneratorHarness.Run(MemberSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "NullableSource", true)
            .Should().Be("v");
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "NullableSource", false)
            .Should().Be("null");
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "NullableToRequired")
            .Should().Be("argument-null");
    }

    /// <summary>
    /// GIVEN field and nullable-source mapping
    /// WHEN the generator emits code
    /// THEN the output MUST stay reflection-free and loop-based, with no LINQ in collection
    /// helpers.
    /// </summary>
    [Fact]
    public void GeneratedCode_ShouldStayReflectionFreeAndLoopBased()
    {
        var run = MapperGeneratorHarness.Run(MemberSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();

        var text = run.Text;
        text.Should().NotContain("System.Reflection")
            .And.NotContain("Activator")
            .And.NotContain("typeof(")
            .And.NotContain("System.Linq");
    }

    /// <summary>
    /// GIVEN a top-level Nullable&lt;T&gt; value source
    /// WHEN the mapper is declared
    /// THEN RESULTMAP002 is still reported.
    /// </summary>
    [Fact]
    public void NullableValueSource_ShouldStillReportResultMap002()
    {
        const string source = """
            using ResulTus.Mapper;
            namespace Sample;
            [Mapper]
            public partial class Bad
            {
                public partial int Map(int? source);
            }
            """;

        var run = MapperGeneratorHarness.Run(source);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP002");
        run.Sources.Should().BeEmpty();
    }
}
