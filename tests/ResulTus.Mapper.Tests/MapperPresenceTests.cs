// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>Existing conditional updates support explicit caller-owned presence without changing null policies.</summary>
public class MapperPresenceTests
{
    private const string Source = """
        using System;
        using ResulTus.Mapper;
        namespace Sample;

        public sealed class Patch
        {
            private bool? _importEnabled;
            private int? _defaultPageSize;
            private string? _name;

            public bool HasImportEnabled { get; init; }
            public bool HasDefaultPageSize { get; init; }
            public bool HasName { get; init; }

            public bool? ImportEnabled
            {
                get => HasImportEnabled ? _importEnabled : throw new InvalidOperationException("Absent value read.");
                init => _importEnabled = value;
            }

            public int? DefaultPageSize
            {
                get => HasDefaultPageSize ? _defaultPageSize : throw new InvalidOperationException("Absent value read.");
                init => _defaultPageSize = value;
            }

            public string? Name
            {
                get => HasName ? _name : throw new InvalidOperationException("Absent value read.");
                init => _name = value;
            }

            public long Id => throw new InvalidOperationException("Excluded identity read.");
        }

        public sealed class Settings
        {
            public bool? ImportEnabled { get; set; } = true;
            public int? DefaultPageSize { get; set; } = 20;
            public string Name { get; set; } = "old";
            public long Id { get => 42; set => throw new InvalidOperationException("Excluded identity written."); }
        }

        [Mapper, MapStrictSource(true), MapStrictTarget(true)]
        public partial class SettingsMapper
        {
            [MapCondition("ImportEnabled", "HasImportEnabled")]
            [MapCondition("DefaultPageSize", "HasDefaultPageSize")]
            [MapCondition("Name", "HasName")]
            [MapIgnoreSource("Id"), MapIgnoreTarget("Id")]
            public partial void Update(Patch source, Settings target);

            [MapCondition("ImportEnabled", "HasImportEnabled")]
            [MapCondition("DefaultPageSize", "HasDefaultPageSize")]
            [MapCondition("Name", "HasName")]
            [MapIgnoreSource("Id"), MapIgnoreTarget("Id")]
            [MapSkipNull]
            public partial void UpdateSkipNull(Patch source, Settings target);
        }

        public static class Probe
        {
            public static bool Missing()
            {
                var target = new Settings();
                new SettingsMapper().Update(new Patch(), target);
                return target.ImportEnabled == true && target.DefaultPageSize == 20
                    && target.Name == "old" && target.Id == 42;
            }

            public static bool NullAndValue()
            {
                var target = new Settings();
                var mapper = new SettingsMapper();
                mapper.Update(new Patch { HasImportEnabled = true, ImportEnabled = null }, target);
                if (target.ImportEnabled is not null || target.DefaultPageSize != 20) return false;
                mapper.Update(new Patch { HasImportEnabled = true, ImportEnabled = false,
                    HasDefaultPageSize = true, DefaultPageSize = null, HasName = true, Name = "new" }, target);
                if (target.ImportEnabled != false || target.DefaultPageSize is not null || target.Name != "new") return false;
                mapper.Update(new Patch { HasDefaultPageSize = true, DefaultPageSize = 50 }, target);
                return target.ImportEnabled == false && target.DefaultPageSize == 50 && target.Name == "new" && target.Id == 42;
            }

            public static bool InvalidNull()
            {
                var target = new Settings();
                try { new SettingsMapper().Update(new Patch { HasName = true, Name = null }, target); }
                catch (InvalidOperationException error) { return error.Message == "Cannot assign null to a non-nullable target member." && target.Name == "old" && target.Id == 42; }
                return false;
            }

            public static bool SkipNull()
            {
                var target = new Settings();
                new SettingsMapper().UpdateSkipNull(new Patch { HasImportEnabled = true, ImportEnabled = null,
                    HasDefaultPageSize = true, DefaultPageSize = null, HasName = true, Name = null }, target);
                return target.ImportEnabled == true && target.DefaultPageSize == 20 && target.Name == "old" && target.Id == 42;
            }
        }
        """;

    /// <summary>Missing members remain untouched, explicit nulls clear nullable values, and exclusions stay excluded.</summary>
    [Theory]
    [InlineData("Missing")]
    [InlineData("NullAndValue")]
    [InlineData("InvalidNull")]
    [InlineData("SkipNull")]
    public void GivenExplicitPresence_WhenUpdating_ThenExistingPoliciesHold(string probe)
    {
        var run = MapperGeneratorHarness.Run(Source);
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().NotContain("ResulTus.Union");
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Probe", probe).Should().Be(true);
    }
}
