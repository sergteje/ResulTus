// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>Updates map into an existing destination instead of constructing a new root.</summary>
public class MapperUpdateTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using ResulTus.Mapper;
        namespace Sample;

        public sealed class S
        {
            public int Id { get; set; }
            public string? Name { get; set; }
            public bool IncludeName { get; set; }
            public int Count;
            public ChildS? Child { get; set; }
            public List<int> Items { get; set; } = new();
        }

        public sealed class ChildS { public int Value { get; set; } }
        public sealed class ChildT { public int Value { get; set; } }

        public sealed class T
        {
            public T(int id) => Id = id;
            public int Id { get; }
            public string? Name { get; set; } = "old";
            public int Count;
            public ChildT? Child { get; set; }
            public int[] Items { get; set; } = [];
        }

        public sealed class CreateT { public int Count { get; set; } }

        [Mapper] public partial class M
        {
            [MapCondition("Name", "IncludeName")]
            public partial void Update(S source, T target);

            [MapSkipNull]
            public partial void UpdateSkipNull(S source, T target);

            public partial CreateT Create(S source);
        }

        public static class Probe
        {
            public static string Update()
            {
                var oldChild = new ChildT { Value = 2 };
                var oldItems = new[] { 1 };
                var target = new T(7) { Child = oldChild, Items = oldItems };
                var same = target;
                var mapper = new M();
                var source = new S { Id = 20, Count = 5, Child = new ChildS { Value = 9 }, Items = new() { 3, 4 } };
                mapper.Update(source, target);
                var first = string.Join("|", ReferenceEquals(target, same), target.Id, target.Count, target.Name,
                    target.Child!.Value, ReferenceEquals(target.Child, oldChild),
                    string.Join(",", target.Items), ReferenceEquals(target.Items, oldItems), mapper.Create(source).Count);
                source.IncludeName = true;
                mapper.Update(source, target);
                return first + "|" + (target.Name is null);
            }

            public static string SkipNull()
            {
                var child = new ChildT { Value = 4 };
                var target = new T(3) { Child = child };
                new M().UpdateSkipNull(new S { Count = 6 }, target);
                return string.Join("|", target.Name, ReferenceEquals(target.Child, child), target.Count);
            }

            public static string NullTarget()
            {
                try { new M().Update(new S(), null!); }
                catch (ArgumentNullException error) { return error.ParamName!; }
                return "missing";
            }

            public static string NullSource()
            {
                try { new M().Update(null!, new T(1)); }
                catch (ArgumentNullException error) { return error.ParamName!; }
                return "missing";
            }
        }
        """;

    /// <summary>GIVEN an existing root WHEN updated THEN its constructor is not used and nested values are replaced.</summary>
    [Fact]
    public void Update_ShouldPreserveRootAndReplaceMembers()
    {
        var run = MapperGeneratorHarness.Run(Source);
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().NotContain("new global::Sample.T");
        var assembly = run.Emit();
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Update")
            .Should().Be("True|7|5|old|9|False|3,4|False|5|True");
    }

    /// <summary>GIVEN skip-null policy WHEN a source member is null THEN the existing member is kept.</summary>
    [Fact]
    public void UpdateSkipNull_ShouldKeepExistingValues()
    {
        var run = MapperGeneratorHarness.Run(Source);
        run.Diagnostics.Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Probe", "SkipNull").Should().Be("old|True|6");
    }

    /// <summary>GIVEN null root arguments WHEN updated THEN the argument is rejected.</summary>
    [Theory]
    [InlineData("NullTarget", "target")]
    [InlineData("NullSource", "source")]
    public void Update_ShouldRejectNullRootArguments(string method, string parameter)
    {
        var run = MapperGeneratorHarness.Run(Source);
        run.Diagnostics.Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Probe", method).Should().Be(parameter);
    }

    /// <summary>GIVEN a null member and a non-nullable target WHEN updating THEN no null is assigned.</summary>
    [Fact]
    public void Update_ShouldRejectNullForNonNullableTarget()
    {
        var run = MapperGeneratorHarness.Run("""
            using System;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class S { public string? Name { get; set; } }
            public sealed class T { public string Name { get; set; } = "old"; }
            [Mapper] public partial class M { public partial void Update(S source, T target); }
            public static class Probe
            {
                public static string Run()
                {
                    var target = new T();
                    try { new M().Update(new S(), target); }
                    catch (InvalidOperationException) { return target.Name; }
                    return "missing";
                }
            }
            """);
        run.Diagnostics.Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Probe", "Run").Should().Be("old");
    }

    /// <summary>GIVEN ignored members WHEN updating THEN their setters are never called.</summary>
    [Fact]
    public void Update_ShouldNotInvokeIgnoredOrConditionalSetters()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class S { public int Id { get; set; } public int Count { get; set; } public bool Flag { get; set; } }
            public sealed class T
            {
                public int Id { get => 7; set => throw new System.InvalidOperationException(); }
                public int Count { get => 8; set => throw new System.InvalidOperationException(); }
            }
            [Mapper] public partial class M
            {
                [MapIgnoreTarget("Id")]
                [MapCondition("Count", "Flag")]
                public partial void Update(S source, T target);
            }
            public static class Probe
            {
                public static int Run()
                {
                    var target = new T();
                    new M().Update(new S(), target);
                    return target.Id + target.Count;
                }
            }
            """);
        run.Diagnostics.Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Probe", "Run").Should().Be(15);
    }

    /// <summary>GIVEN a nullable flattened path or nullable value THEN the generated update reads it once and honors the null policy.</summary>
    [Fact]
    public void Update_ShouldMapNullableValuesAndPathsOnce()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Child { public int? Number { get; set; } }
            public sealed class S
            {
                private readonly Child? _child;
                public S(Child? child) => _child = child;
                public int Reads { get; private set; }
                public Child? Nested { get { Reads++; return _child; } }
            }
            public sealed class T { public required int? Value { get; set; } }
            [Mapper] public partial class M
            {
                [MapProperty("Nested.Number", "Value")]
                public partial void Update(S source, T target);
                [MapProperty("Nested.Number", "Value")]
                [MapSkipNull]
                public partial void Skip(S source, T target);
            }
            public static class Probe
            {
                public static string Run()
                {
                    var target = new T { Value = 9 };
                    var source = new S(new Child { Number = 5 });
                    var missing = new S(null);
                    var mapper = new M();
                    mapper.Update(source, target);
                    var first = target.Value;
                    mapper.Skip(missing, target);
                    var second = target.Value;
                    mapper.Update(missing, target);
                    return string.Join("|", first, second, target.Value is null, source.Reads, missing.Reads);
                }
            }
            """);
        run.Diagnostics.Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Probe", "Run").Should().Be("5|5|True|1|2");
    }

    /// <summary>GIVEN skip-null on a creation mapping THEN a configuration diagnostic is emitted.</summary>
    [Fact]
    public void Create_SkipNull_ShouldReportResultMap003()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus.Mapper;
            public class S { public int Value { get; set; } }
            public class T { public int Value { get; set; } }
            [Mapper] public partial class M { [MapSkipNull] public partial T Create(S source); }
            """);
        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP003");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN an unsupported update signature THEN the mapping diagnostic is emitted.</summary>
    [Theory]
    [InlineData("public partial void Update(S source, ref T target);")]
    [InlineData("public partial void Update(S source, int target);")]
    [InlineData("public partial void Update(S source, T target, int other);")]
    public void Update_InvalidSignature_ShouldReportResultMap002(string method)
    {
        var run = MapperGeneratorHarness.Run("using ResulTus.Mapper; public class S {} public class T {}"
            + "[Mapper] public partial class M { " + method + " }");
        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP002");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN an explicitly mapped immutable target THEN the mapping diagnostic is emitted.</summary>
    [Theory]
    [InlineData("public int Value { get; init; }")]
    [InlineData("public readonly int Value;")]
    public void Update_ImmutableTarget_ShouldReportResultMap003(string targetMember)
    {
        var run = MapperGeneratorHarness.Run("using ResulTus.Mapper; public class S { public int Value { get; set; } }"
            + "public class T { " + targetMember + " }"
            + "[Mapper] public partial class M { [MapProperty(\"Value\", \"Value\")] public partial void Update(S source, T target); }");
        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP003");
        run.Sources.Should().BeEmpty();
    }
}
