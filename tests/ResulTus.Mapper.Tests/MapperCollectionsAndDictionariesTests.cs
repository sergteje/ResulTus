// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;

namespace ResulTus.Mapper.Tests;

/// <summary>Tests for dictionary mapping and loop-based optimized collection generation.</summary>
public class MapperCollectionsAndDictionariesTests
{
    private const string CollectionSource = """
        using System.Collections.Generic;
        using System.Linq;
        using ResulTus.Mapper;

        namespace Sample;

        public sealed class Item
        {
            public string Sku { get; set; } = "";
            public int Qty { get; set; }
        }

        public sealed class ItemDto
        {
            public string Sku { get; set; } = "";
            public int Qty { get; set; }
        }

        public sealed class Bag
        {
            public int[] Numbers { get; set; } = [];
            public List<string> Tags { get; set; } = [];
            public IEnumerable<string> Sequence { get; set; } = [];
            public List<string> SetView { get; set; } = [];
            public Dictionary<string, int> Scores { get; set; } = new();
            public Dictionary<string, Item> Items { get; set; } = new();
            public IReadOnlyDictionary<string, Item>? MaybeItems { get; set; }
            public List<string>? Optional { get; set; }
            public Dictionary<string, int>? OptionalScores { get; set; }
        }

        public sealed class BagDto
        {
            public HashSet<int> Numbers { get; set; } = [];
            public string[] Tags { get; set; } = [];
            public IReadOnlySet<string> Sequence { get; set; } = new HashSet<string>();
            public ISet<string> SetView { get; set; } = new HashSet<string>();
            public IReadOnlyDictionary<string, int> Scores { get; set; } = new Dictionary<string, int>();
            public Dictionary<string, ItemDto> Items { get; set; } = new();
            public Dictionary<string, ItemDto>? MaybeItems { get; set; }
            public List<string>? Optional { get; set; }
            public IReadOnlyDictionary<string, int>? OptionalScores { get; set; }
        }

        [Mapper]
        public partial class BagMapper
        {
            public partial BagDto ToDto(Bag source);
        }

        public static class Probe
        {
            public static string Present()
            {
                var dto = new BagMapper().ToDto(new Bag
                {
                    Numbers = [3, 1, 2],
                    Tags = ["b", "a"],
                    Sequence = new List<string> { "y", "x" },
                    SetView = ["p", "q"],
                    Scores = new Dictionary<string, int> { ["b"] = 2, ["a"] = 1 },
                    Items = new Dictionary<string, Item> { ["k"] = new Item { Sku = "SKU", Qty = 4 } },
                    MaybeItems = new Dictionary<string, Item> { ["m"] = new Item { Sku = "M", Qty = 5 } },
                    Optional = ["o"],
                    OptionalScores = new Dictionary<string, int> { ["z"] = 9 },
                });
                return string.Join("|",
                    string.Join(",", dto.Numbers.OrderBy(x => x)),
                    string.Join(",", dto.Tags),
                    string.Join(",", dto.Sequence.OrderBy(x => x)),
                    string.Join(",", dto.SetView.OrderBy(x => x)),
                    dto.Scores["a"], dto.Scores["b"],
                    dto.Items["k"].Sku, dto.Items["k"].Qty,
                    dto.MaybeItems!["m"].Sku,
                    string.Join(",", dto.Optional!),
                    dto.OptionalScores!["z"]);
            }

            public static string Nulls()
            {
                var dto = new BagMapper().ToDto(new Bag
                {
                    Numbers = [],
                    Tags = [],
                    Sequence = [],
                    SetView = [],
                    Scores = new Dictionary<string, int>(),
                    Items = new Dictionary<string, Item>(),
                    MaybeItems = null,
                    Optional = null,
                    OptionalScores = null,
                });
                return string.Join("|",
                    dto.Numbers.Count, dto.Tags.Length, dto.Sequence.Count, dto.SetView.Count,
                    dto.Scores.Count, dto.Items.Count,
                    dto.MaybeItems is null ? "null" : "set",
                    dto.Optional is null ? "null" : "set",
                    dto.OptionalScores is null ? "null" : "set");
            }
        }
        """;

    /// <summary>
    /// GIVEN arrays, lists, enumerables and dictionaries
    /// WHEN the mapper targets sets, arrays, interfaces and dictionaries
    /// THEN every collection and dictionary MUST map correctly and null collections MUST stay null.
    /// </summary>
    [Fact]
    public void CollectionsAndDictionaries_ShouldMapAndPreserveNulls()
    {
        var run = MapperGeneratorHarness.Run(CollectionSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Present")
            .Should().Be("1,2,3|b,a|x,y|p,q|1|2|SKU|4|M|o|9");
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Nulls")
            .Should().Be("0|0|0|0|0|0|null|null|null");
    }

    /// <summary>
    /// GIVEN collection mapping
    /// WHEN the generator emits helpers
    /// THEN it MUST use loops and collections without LINQ or reflection, and pre-size from
    /// Length/Count.
    /// </summary>
    [Fact]
    public void GeneratedCollections_ShouldUseLoopsWithoutLinqOrReflection()
    {
        var run = MapperGeneratorHarness.Run(CollectionSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();

        var text = run.Text;
        text.Should().Contain("foreach")
            .And.Contain("new global::System.Collections.Generic.HashSet")
            .And.Contain("new global::System.Collections.Generic.Dictionary")
            .And.NotContain("System.Linq")
            .And.NotContain("Enumerable.")
            .And.NotContain("System.Reflection")
            .And.NotContain("Activator")
            .And.NotContain("typeof(");
    }

    /// <summary>
    /// GIVEN a key/value pair sequence and a custom key converter
    /// WHEN mapping into a dictionary
    /// THEN keys and values MUST convert through the existing pipeline.
    /// </summary>
    [Fact]
    public void DictionaryFromKeyValuePairsAndConverter_ShouldMap()
    {
        const string source = """
            using System.Collections.Generic;
            using ResulTus.Mapper;
            namespace Sample;

            public sealed class KvSource
            {
                public IEnumerable<KeyValuePair<string, int>> Pairs { get; set; } = [];
                public Dictionary<int, string> Keyed { get; set; } = new();
            }
            public sealed class KvTarget
            {
                public Dictionary<string, long> Pairs { get; set; } = new();
                public Dictionary<string, string> Keyed { get; set; } = new();
            }
            [Mapper]
            public partial class KvMapper
            {
                public partial KvTarget Map(KvSource source);

                [MapConverter]
                private static string KeyToString(int value) => "K" + value;
            }
            public static class Probe
            {
                public static string Run()
                {
                    var target = new KvMapper().Map(new KvSource
                    {
                        Pairs = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 },
                        Keyed = new Dictionary<int, string> { [7] = "seven" },
                    });
                    return string.Join("|", target.Pairs["a"], target.Pairs["b"], target.Keyed["K7"]);
                }
            }
            """;

        var run = MapperGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Run").Should().Be("1|2|seven");
    }

    /// <summary>GIVEN a legal enumerable with a misleading Count THEN the actual elements determine the array.</summary>
    [Fact]
    public void ArrayMapping_ShouldUseEnumerationInsteadOfUnrelatedCount()
    {
        const string source = """
            using System;
            using System.Collections;
            using System.Collections.Generic;
            using System.Linq;
            using ResulTus.Mapper;

            public sealed class Arbitrary(int count) : IEnumerable<int>
            {
                public int Count => count;
                public IEnumerator<int> GetEnumerator() { yield return 7; yield return 8; }
                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            // A collection count may be stale before enumeration (and is exposed explicitly here).
            public sealed class Counted(int count) : IReadOnlyCollection<int>
            {
                int IReadOnlyCollection<int>.Count => count;
                public IEnumerator<int> GetEnumerator() { yield return 9; yield return 10; }
                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            [Mapper]
            public partial class M
            {
                public partial long[] Map(Arbitrary source);
                public partial long[] MapCounted(Counted source);
                public partial long[] MapUnknown(IEnumerable<int> source);
                public partial long[]? MapNullable(IReadOnlyCollection<int>? source);
                public partial long[] MapList(List<int> source);
                public partial long[] MapArray(int[] source);
                public partial long[][] MapJagged(List<int[]> source);
            }

            public static class Probe
            {
                public static string Run()
                {
                    var m = new M();
                    return string.Join("|",
                        string.Join(",", m.Map(new Arbitrary(0))),
                        string.Join(",", m.Map(new Arbitrary(9))),
                        string.Join(",", m.MapCounted(new Counted(0))),
                        string.Join(",", m.MapCounted(new Counted(1))),
                        string.Join(",", m.MapCounted(new Counted(12))),
                        string.Join(",", m.MapUnknown(Enumerable.Range(1, 2))),
                        m.MapNullable(null) is null,
                        string.Join(",", m.MapNullable(new int[] { 13, 14 })!),
                        string.Join(",", m.MapList([3, 4])),
                        string.Join(",", m.MapArray([5, 6])),
                        string.Join(",", m.MapJagged([[11, 12]])[0]));
                }
            }
            """;

        var run = MapperGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        run.Compilation.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning)
            .Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(assembly, "Probe", "Run")
            .Should().Be("7,8|7,8|9,10|9,10|9,10|1,2|True|13,14|3,4|5,6|11,12");
    }

    /// <summary>GIVEN distinct source keys with the same converted key THEN the last enumerated value wins.</summary>
    [Fact]
    public void DictionaryMapping_ShouldKeepLastValueOnConvertedKeyCollision()
    {
        const string source = """
            using System.Collections.Generic;
            using System.Globalization;
            using ResulTus.Mapper;

            [Mapper]
            public partial class M
            {
                public partial Dictionary<int, int> Map(IEnumerable<KeyValuePair<string, int>> source);
                [MapConverter]
                private static int ToInt(string key) => int.Parse(key, CultureInfo.InvariantCulture);
            }

            public static class Probe
            {
                public static string Run()
                {
                    var m = new M();
                    var result = m.Map([new("1", 10), new("01", 20)]);
                    return $"{result.Count}|{result[1]}";
                }
            }
            """;

        var run = MapperGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        MapperGeneratorHarness.InvokeStatic(assembly, "Probe", "Run").Should().Be("1|20");
    }

    /// <summary>
    /// GIVEN a non-dictionary source
    /// WHEN the target member is a dictionary
    /// THEN RESULTMAP004 MUST be reported.
    /// </summary>
    [Fact]
    public void NonDictionarySource_ToDictionaryTarget_ShouldReportResultMap004()
    {
        const string source = """
            using System.Collections.Generic;
            using ResulTus.Mapper;
            namespace Sample;

            public sealed class Source { public List<string> Values { get; set; } = []; }
            public sealed class Target { public Dictionary<string, string> Values { get; set; } = new(); }
            [Mapper]
            public partial class Bad
            {
                public partial Target Map(Source source);
            }
            """;

        var run = MapperGeneratorHarness.Run(source);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP004");
        run.Sources.Should().BeEmpty();
    }
}
