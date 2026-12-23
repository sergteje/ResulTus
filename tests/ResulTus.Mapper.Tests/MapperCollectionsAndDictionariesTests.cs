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
