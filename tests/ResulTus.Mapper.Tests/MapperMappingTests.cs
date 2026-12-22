// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>Generated convention mapping: objects, records, structs, nesting, cycles and collections.</summary>
public class MapperMappingTests
{
    private const string BasicSource = """
        using ResulTus.Mapper;

        namespace Sample;

        public class BaseEntity
        {
            public int Id { get; set; }
        }

        public sealed class Order : BaseEntity
        {
            public string Name { get; set; } = "";
            public int Count { get; set; }
            public int? OptionalCount { get; set; }
        }

        public class BaseDto
        {
            public int Id { get; set; }
        }

        public sealed class OrderDto : BaseDto
        {
            public string Name { get; set; } = "";
            public int Count { get; set; }
            public int? OptionalCount { get; set; }
            public string Computed => Name;
        }

        public sealed class Metric
        {
            public int Value { get; set; }
            public int? Optional { get; set; }
        }

        public sealed class MetricDto
        {
            public long Value { get; set; }
            public long? Optional { get; set; }
        }

        public sealed record OrderRecordDto(int Id, string Name);

        public struct Point
        {
            public int X { get; set; }
            public int Y { get; set; }
        }

        public struct PointSource
        {
            public int X { get; set; }
            public int Y { get; set; }
        }

        [Mapper]
        public partial class OrderMapper
        {
            public partial OrderDto ToDto(Order source);
            public partial Order ToEntity(OrderDto source);
            public partial OrderRecordDto ToRecord(Order source);
            public partial Point ToPoint(PointSource source);
            public partial MetricDto ToMetric(Metric source);
        }

        public static class Probe
        {
            public static string Both()
            {
                var mapper = new OrderMapper();
                var order = new Order { Id = 7, Name = "Ann", Count = 3, OptionalCount = 9 };
                var dto = mapper.ToDto(order);
                var entity = mapper.ToEntity(dto);
                var record = mapper.ToRecord(order);
                var metric = mapper.ToMetric(new Metric { Value = 5, Optional = 7 });
                return string.Join("|",
                    dto.Id, dto.Name, dto.Count, dto.OptionalCount, dto.Computed,
                    entity.Id, entity.Name, entity.Count, entity.OptionalCount,
                    record.Id, record.Name,
                    metric.Value, metric.Optional);
            }

            public static string Point()
            {
                var target = new OrderMapper().ToPoint(new PointSource { X = 2, Y = 5 });
                return string.Join("|", target.X, target.Y);
            }

            public static string NullSource()
            {
                try
                {
                    new OrderMapper().ToDto(null!);
                    return "no-throw";
                }
                catch (System.ArgumentNullException)
                {
                    return "argument-null";
                }
            }
        }
        """;

    /// <summary>GIVEN classes with inherited members WHEN mapped THEN matched properties and implicit conversions map both ways.</summary>
    [Fact]
    public void BasicMapping_ShouldMapInheritedMembersAndImplicitConversions()
    {
        var run = MapperGeneratorHarness.Run(BasicSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Both")
            .Should().Be("7|Ann|3|9|Ann|7|Ann|3|9|7|Ann|5|7");
    }

    /// <summary>GIVEN a struct source WHEN mapped THEN a struct target is constructed with mapped properties.</summary>
    [Fact]
    public void StructMapping_ShouldConstructTheTarget()
    {
        var run = MapperGeneratorHarness.Run(BasicSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Point")
            .Should().Be("2|5");
    }

    /// <summary>GIVEN a null top-level reference source WHEN mapped THEN ArgumentNullException is thrown.</summary>
    [Fact]
    public void TopLevelNullSource_ShouldThrowArgumentNullException()
    {
        var run = MapperGeneratorHarness.Run(BasicSource);
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "NullSource")
            .Should().Be("argument-null");
    }

    private const string NestedSource = """
        using ResulTus.Mapper;

        namespace Sample;

        public sealed class Address
        {
            public string Street { get; set; } = "";
        }

        public sealed class AddressDto
        {
            public string Street { get; set; } = "";
        }

        public sealed class Person
        {
            public string Name { get; set; } = "";
            public Address? Address { get; set; }
        }

        public sealed class PersonDto
        {
            public string Name { get; set; } = "";
            public AddressDto? Address { get; set; }
        }

        public sealed class Node
        {
            public string Name { get; set; } = "";
            public Node? Next { get; set; }
        }

        public sealed class NodeDto
        {
            public string Name { get; set; } = "";
            public NodeDto? Next { get; set; }
        }

        [Mapper]
        public partial class PersonMapper
        {
            public partial PersonDto ToDto(Person source);
            public partial NodeDto ToNodeDto(Node source);
        }

        public static class Probe
        {
            public static string Nested()
            {
                var mapper = new PersonMapper();
                var withAddress = mapper.ToDto(new Person
                {
                    Name = "Ann",
                    Address = new Address { Street = "Main 1" },
                });
                var without = mapper.ToDto(new Person { Name = "Bob", Address = null });
                return string.Join("|",
                    withAddress.Name,
                    withAddress.Address!.Street,
                    without.Name,
                    without.Address is null ? "null" : "set");
            }

            public static string Chain()
            {
                var mapped = new PersonMapper().ToNodeDto(
                    new Node { Name = "one", Next = new Node { Name = "two" } });
                return string.Join("|",
                    mapped.Name,
                    mapped.Next!.Name,
                    mapped.Next.Next is null ? "end" : "more");
            }
        }
        """;

    /// <summary>GIVEN a nested object WHEN mapped THEN nested values map and a null nested source maps to null.</summary>
    [Fact]
    public void NestedMapping_ShouldMapNestedObjectsAndPropagateNull()
    {
        var run = MapperGeneratorHarness.Run(NestedSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Nested")
            .Should().Be("Ann|Main 1|Bob|null");
    }

    /// <summary>GIVEN a cyclic object type WHEN generated THEN recursive helpers compile and map a chain.</summary>
    [Fact]
    public void CyclicMapping_ShouldCompileAndMapAChain()
    {
        var run = MapperGeneratorHarness.Run(NestedSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Chain")
            .Should().Be("one|two|end");
    }

    private const string CollectionSource = """
        using System.Collections.Generic;
        using ResulTus.Mapper;

        namespace Sample;

        public sealed class Line
        {
            public string Sku { get; set; } = "";
            public int Quantity { get; set; }
        }

        public sealed class LineDto
        {
            public string Sku { get; set; } = "";
            public int Quantity { get; set; }
        }

        public sealed class Batch
        {
            public IEnumerable<Line> Lines { get; set; } = [];
            public List<string> Names { get; set; } = [];
            public List<Line>? OptionalLines { get; set; }
        }

        public sealed class BatchDto
        {
            public List<LineDto> Lines { get; set; } = [];
            public string[] Names { get; set; } = [];
            public List<LineDto>? OptionalLines { get; set; }
        }

        [Mapper]
        public partial class BatchMapper
        {
            public partial BatchDto ToDto(Batch source);
            public partial List<LineDto> ToDtoList(IEnumerable<Line> source);
        }

        public static class Probe
        {
            public static string Collections()
            {
                var mapper = new BatchMapper();
                var dto = mapper.ToDto(new Batch
                {
                    Lines = new List<Line>
                    {
                        new() { Sku = "A", Quantity = 1 },
                        new() { Sku = "B", Quantity = 2 },
                    },
                    Names = ["x", "y"],
                    OptionalLines = null,
                });
                var withLines = mapper.ToDto(new Batch
                {
                    Lines = new List<Line>(),
                    Names = new List<string>(),
                    OptionalLines = [new Line { Sku = "C", Quantity = 3 }],
                });
                var list = mapper.ToDtoList(new List<Line> { new() { Sku = "D", Quantity = 4 } });
                return string.Join("|",
                    dto.Lines.Count,
                    dto.Lines[0].Sku,
                    dto.Lines[1].Quantity,
                    string.Join(",", dto.Names),
                    dto.OptionalLines is null ? "null" : "set",
                    withLines.OptionalLines![0].Sku,
                    list.Count,
                    list[0].Sku);
            }
        }
        """;

    /// <summary>GIVEN collections WHEN mapped THEN elements convert and collection shapes change as declared.</summary>
    [Fact]
    public void Collections_ShouldMapElementsAndNullCollections()
    {
        var run = MapperGeneratorHarness.Run(CollectionSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Collections")
            .Should().Be("2|A|2|x,y|null|C|1|D");
    }
}
