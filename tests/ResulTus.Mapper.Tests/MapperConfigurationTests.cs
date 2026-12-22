// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>Declarative configuration: MapProperty, ignores, conditions and converters.</summary>
public class MapperConfigurationTests
{
    private const string RenameSource = """
        using ResulTus.Mapper;

        namespace Sample;

        public sealed class Customer
        {
            public int Id { get; set; }
            public string FullName { get; set; } = "";
        }

        public sealed class CustomerDto
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
        }

        public sealed class RenamedCtorSource
        {
            public string FullName { get; set; } = "";
        }

        public sealed record RenamedCtorDto(string Name);

        [Mapper]
        public partial class CustomerMapper
        {
            [MapProperty("FullName", "Name")]
            public partial CustomerDto ToDto(Customer source);

            [MapProperty("Name", "FullName")]
            public partial Customer ToEntity(CustomerDto source);

            [MapProperty("FullName", "Name")]
            public partial RenamedCtorDto ToRecord(RenamedCtorSource source);
        }

        public static class Probe
        {
            public static string Both()
            {
                var mapper = new CustomerMapper();
                var dto = mapper.ToDto(new Customer { Id = 4, FullName = "Ann Lee" });
                var entity = mapper.ToEntity(dto);
                var record = mapper.ToRecord(new RenamedCtorSource { FullName = "Renamed" });
                return string.Join("|", dto.Id, dto.Name, entity.Id, entity.FullName, record.Name);
            }
        }
        """;

    /// <summary>GIVEN MapProperty renames WHEN mapped THEN both directions use the declared pairs.</summary>
    [Fact]
    public void MapProperty_ShouldMapRenamedMembersInBothDirections()
    {
        var run = MapperGeneratorHarness.Run(RenameSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Both")
            .Should().Be("4|Ann Lee|4|Ann Lee|Renamed");
    }

    private const string IgnoreSource = """
        using ResulTus.Mapper;

        namespace Sample;

        public sealed class Account
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public string Secret { get; set; } = "";
        }

        public sealed class AccountDto
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public string? Secret { get; set; }
            public string? Extra { get; set; }
        }

        [Mapper]
        public partial class AccountMapper
        {
            [MapIgnoreSource("Secret")]
            [MapIgnoreTarget("Extra")]
            public partial AccountDto ToDto(Account source);
        }

        public static class Probe
        {
            public static string Dto()
            {
                var dto = new AccountMapper().ToDto(new Account { Id = 1, Name = "Ops", Secret = "hidden" });
                return string.Join("|", dto.Id, dto.Name, dto.Secret ?? "null", dto.Extra ?? "null");
            }
        }
        """;

    /// <summary>GIVEN ignored source and target members WHEN mapped THEN they stay at their defaults.</summary>
    [Fact]
    public void IgnoreAttributes_ShouldLeaveIgnoredMembersAtTheirDefaults()
    {
        var run = MapperGeneratorHarness.Run(IgnoreSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Dto")
            .Should().Be("1|Ops|null|null");
    }

    private const string ConditionSource = """
        using ResulTus.Mapper;

        namespace Sample;

        public sealed class Contact
        {
            public string Name { get; set; } = "";
            public string Email { get; set; } = "";
            public bool IncludeEmail { get; set; }
        }

        public sealed class ContactDto
        {
            public string Name { get; set; } = "";
            public string? Email { get; set; }
        }

        [Mapper]
        public partial class ContactMapper
        {
            [MapCondition("Email", "IncludeEmail")]
            public partial ContactDto ToDto(Contact source);
        }

        public static class Probe
        {
            public static string Both()
            {
                var mapper = new ContactMapper();
                var included = mapper.ToDto(new Contact
                {
                    Name = "Ann",
                    Email = "ann@example.test",
                    IncludeEmail = true,
                });
                var excluded = mapper.ToDto(new Contact
                {
                    Name = "Bob",
                    Email = "bob@example.test",
                    IncludeEmail = false,
                });
                return string.Join("|", included.Name, included.Email, excluded.Name, excluded.Email ?? "null");
            }
        }
        """;

    /// <summary>GIVEN MapCondition WHEN the source flag is true or false THEN the target member follows the flag.</summary>
    [Fact]
    public void MapCondition_ShouldApplyOrOmitTheConditionalMember()
    {
        var run = MapperGeneratorHarness.Run(ConditionSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Both")
            .Should().Be("Ann|ann@example.test|Bob|null");
    }

    private const string ConverterSource = """
        using System.Globalization;
        using ResulTus.Mapper;

        namespace Sample;

        public sealed class Event
        {
            public System.DateTime CreatedAt { get; set; }
            public int Count { get; set; }
        }

        public sealed class EventDto
        {
            public string CreatedAt { get; set; } = "";
            public string CountLabel { get; set; } = "";
        }

        [Mapper]
        public partial class EventMapper
        {
            [MapProperty("Count", "CountLabel")]
            public partial EventDto ToDto(Event source);

            [MapConverter]
            private static string FormatDate(System.DateTime value)
                => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            [MapConverter]
            private string FormatCount(int value)
                => "n=" + value.ToString(CultureInfo.InvariantCulture);
        }

        public static class Probe
        {
            public static string Map()
            {
                var dto = new EventMapper().ToDto(new Event
                {
                    CreatedAt = new System.DateTime(2026, 12, 22),
                    Count = 5,
                });
                return dto.CreatedAt + "|" + dto.CountLabel;
            }
        }
        """;

    /// <summary>GIVEN custom converters WHEN mapped THEN static and instance converters handle matching pairs.</summary>
    [Fact]
    public void Converters_ShouldMapMatchingTypePairs()
    {
        var run = MapperGeneratorHarness.Run(ConverterSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Map")
            .Should().Be("2026-12-22|n=5");
    }
}
