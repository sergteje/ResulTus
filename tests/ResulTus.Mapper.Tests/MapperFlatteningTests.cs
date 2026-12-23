// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>
/// Tests for convention flattening, dotted source paths and null-safe path access.
/// </summary>
public class MapperFlatteningTests
{
    private const string FlatteningSource = """
        using ResulTus.Mapper;

        namespace Sample;

        public sealed class Address
        {
            public string City { get; set; } = "";
            public string Zip { get; set; } = "";
            public int Number { get; set; }
        }

        public sealed class Customer
        {
            public string Name { get; set; } = "";
            public Address? Address { get; set; }
        }

        public sealed class Order
        {
            public Customer? Customer { get; set; }
            public string Status { get; set; } = "";
            public string CustomerName { get; set; } = "DIRECT";
        }

        public sealed class OrderDto
        {
            public string CustomerName { get; set; } = "";
            public string? CustomerAddressCity { get; set; }
            public string? CustomerAddressZip { get; set; }
            public int CustomerAddressNumber { get; set; }
            public string Status { get; set; } = "";
        }

        public sealed record OrderSummaryDto(string CustomerName, string CustomerAddressCity);

        [Mapper]
        public partial class OrderMapper
        {
            public partial OrderDto ToDto(Order source);
            public partial OrderSummaryDto ToSummary(Order source);
        }

        public static class Probe
        {
            public static string Full()
            {
                var mapper = new OrderMapper();
                var order = new Order
                {
                    Customer = new Customer
                    {
                        Name = "Ann",
                        Address = new Address { City = "Madrid", Zip = "28001", Number = 7 },
                    },
                    Status = "Open",
                    CustomerName = "Direct",
                };
                var dto = mapper.ToDto(order);
                var summary = mapper.ToSummary(order);
                return string.Join("|",
                    dto.CustomerName, dto.CustomerAddressCity, dto.CustomerAddressZip,
                    dto.CustomerAddressNumber, dto.Status,
                    summary.CustomerName, summary.CustomerAddressCity);
            }

            public static string NullCustomer()
            {
                var dto = new OrderMapper().ToDto(new Order
                {
                    Customer = null,
                    Status = "Open",
                    CustomerName = "Direct",
                });
                return string.Join("|",
                    dto.CustomerName, dto.CustomerAddressCity ?? "null",
                    dto.CustomerAddressZip ?? "null", dto.CustomerAddressNumber);
            }

            public static string NullAddress()
            {
                var dto = new OrderMapper().ToDto(new Order
                {
                    Customer = new Customer { Name = "Ann", Address = null },
                    Status = "Open",
                    CustomerName = "Direct",
                });
                return string.Join("|",
                    dto.CustomerName, dto.CustomerAddressCity ?? "null",
                    dto.CustomerAddressZip ?? "null", dto.CustomerAddressNumber);
            }
        }
        """;

    /// <summary>
    /// GIVEN nested source properties
    /// WHEN convention mapping flattens them
    /// THEN multi-level paths MUST map, exact-name source properties MUST win, constructor
    /// parameters MUST flatten too, and nullable intermediates MUST map null or default without
    /// throwing.
    /// </summary>
    [Fact]
    public void ConventionFlattening_ShouldMapNestedPathsAndPreferExactNames()
    {
        var run = MapperGeneratorHarness.Run(FlatteningSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Full")
            .Should().Be("Direct|Madrid|28001|7|Open|Direct|Madrid");
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "NullCustomer")
            .Should().Be("Direct|null|null|0");
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "NullAddress")
            .Should().Be("Direct|null|null|0");
    }

    /// <summary>
    /// GIVEN a flattened nullable path
    /// WHEN the generator emits the mapping
    /// THEN it MUST use null-conditional access, avoid reading the leaf twice and stay reflection
    /// free.
    /// </summary>
    [Fact]
    public void GeneratedFlattening_ShouldUseNullConditionalAccessAndBeReflectionFree()
    {
        var run = MapperGeneratorHarness.Run(FlatteningSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();

        var text = run.Text;
        text.Should().Contain("?.Address?.City")
            .And.Contain(" is global::System.Int32 ")
            .And.NotContain("System.Reflection")
            .And.NotContain("Activator")
            .And.NotContain("GetProperty")
            .And.NotContain("typeof(");
    }

    /// <summary>
    /// GIVEN nullable value intermediates and nullable value targets
    /// WHEN convention flattening maps a nested struct property
    /// THEN it MUST map the value when present and null/default when absent.
    /// </summary>
    [Fact]
    public void NullableValueIntermediate_ShouldMapNullOrDefaultWhenAbsent()
    {
        const string source = """
            using ResulTus.Mapper;
            namespace Sample;

            public struct Coordinates { public int X { get; set; } }
            public sealed class Holder
            {
                public Coordinates? Coordinates { get; set; }
                public string Label { get; set; } = "";
            }
            public sealed class HolderDto
            {
                public int? CoordinatesX { get; set; }
                public string Label { get; set; } = "";
            }
            public sealed record RequiredDto(int CoordinatesX, string Label);

            [Mapper]
            public partial class HolderMapper
            {
                public partial HolderDto ToDto(Holder source);
                public partial RequiredDto ToRequired(Holder source);
            }

            public static class Probe
            {
                public static string Present()
                {
                    var holder = new Holder { Coordinates = new Coordinates { X = 9 }, Label = "a" };
                    var dto = new HolderMapper().ToDto(holder);
                    var required = new HolderMapper().ToRequired(holder);
                    return $"{dto.CoordinatesX}|{required.CoordinatesX}|{dto.Label}|{required.Label}";
                }

                public static string Absent()
                {
                    var holder = new Holder { Coordinates = null, Label = "b" };
                    var dto = new HolderMapper().ToDto(holder);
                    var required = new HolderMapper().ToRequired(holder);
                    return $"{dto.CoordinatesX?.ToString() ?? "null"}|{required.CoordinatesX}|{dto.Label}";
                }
            }
            """;

        var run = MapperGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Present").Should().Be("9|9|a|a");
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Absent").Should().Be("null|0|b");
    }

    /// <summary>
    /// GIVEN explicit dotted <c>[MapProperty]</c> source paths
    /// WHEN the mapper maps properties and constructor parameters
    /// THEN the paths MUST resolve through nullable intermediates and map the leaf values.
    /// </summary>
    [Fact]
    public void ExplicitPaths_ShouldResolveForPropertiesAndConstructorParameters()
    {
        const string source = """
            using ResulTus.Mapper;
            namespace Sample;

            public sealed class Address { public string City { get; set; } = ""; }
            public sealed class Source
            {
                public Address Shipping { get; set; } = new();
                public Address? Billing { get; set; }
                public string Label { get; set; } = "";
            }
            public sealed class Target
            {
                public string DisplayCity { get; set; } = "";
                public string? BilledCity { get; set; }
            }
            public sealed record RecordTarget(string Destination, string? BilledCity);

            [Mapper]
            public partial class PathMapper
            {
                [MapProperty("Shipping.City", "DisplayCity")]
                [MapProperty("Billing.City", "BilledCity")]
                public partial Target ToTarget(Source source);

                [MapProperty("Shipping.City", "Destination")]
                [MapProperty("Billing.City", "BilledCity")]
                public partial RecordTarget ToRecord(Source source);
            }

            public static class Probe
            {
                public static string Map(string? billingCity)
                {
                    var source = new Source
                    {
                        Shipping = new Address { City = "Madrid" },
                        Billing = billingCity is null ? null : new Address { City = billingCity },
                    };
                    var target = new PathMapper().ToTarget(source);
                    var record = new PathMapper().ToRecord(source);
                    return string.Join("|", target.DisplayCity, target.BilledCity ?? "null",
                        record.Destination, record.BilledCity ?? "null");
                }
            }
            """;

        var run = MapperGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Map", "Barcelona")
            .Should().Be("Madrid|Barcelona|Madrid|Barcelona");
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Map", (object?)null)
            .Should().Be("Madrid|null|Madrid|null");
    }

    /// <summary>
    /// GIVEN two source paths that flatten to the same target name
    /// WHEN no explicit mapping disambiguates them
    /// THEN RESULTMAP007 MUST be reported and no source emitted.
    /// </summary>
    [Fact]
    public void AmbiguousFlattening_ShouldReportResultMap007()
    {
        var run = MapperGeneratorHarness.Run(AmbiguousSource);

        var diagnostic = run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMAP007").Subject;
        diagnostic.Severity.Should().Be(Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("ABC")
            .And.Contain("A.BC")
            .And.Contain("AB.C");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN the same ambiguous source shape
    /// WHEN an explicit dotted [MapProperty] resolves it
    /// THEN the mapping MUST compile and use the chosen path.
    /// </summary>
    [Fact]
    public void AmbiguousFlattening_WithExplicitPath_ShouldResolve()
    {
        const string source = """
            using ResulTus.Mapper;
            namespace Sample;

            public sealed class Holder1 { public string BC { get; set; } = ""; }
            public sealed class Holder2 { public string C { get; set; } = ""; }
            public sealed class AmbiguousSource
            {
                public Holder1 A { get; set; } = new();
                public Holder2 AB { get; set; } = new();
            }
            public sealed class AmbiguousTarget
            {
                public string ABC { get; set; } = "";
            }

            [Mapper]
            public partial class ResolvedMapper
            {
                [MapProperty("AB.C", "ABC")]
                public partial AmbiguousTarget Map(AmbiguousSource source);
            }

            public static class Probe
            {
                public static string Run()
                {
                    var source = new AmbiguousSource
                    {
                        A = new Holder1 { BC = "from-a" },
                        AB = new Holder2 { C = "from-ab" },
                    };
                    return new ResolvedMapper().Map(source).ABC;
                }
            }
            """;

        var run = MapperGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Run").Should().Be("from-ab");
    }

    /// <summary>
    /// GIVEN a missing dotted explicit path or one excluded by [MapIgnoreSource]
    /// WHEN the generator maps
    /// THEN RESULTMAP003 MUST be reported.
    /// </summary>
    [Theory]
    [InlineData("[MapProperty(\"Shipping.Missing\", \"DisplayCity\")]")]
    [InlineData("[MapIgnoreSource(\"Shipping\")] [MapProperty(\"Shipping.City\", \"DisplayCity\")]")]
    public void InvalidExplicitPath_ShouldReportResultMap003(string attributes)
    {
        var source = $$"""
            using ResulTus.Mapper;
            namespace Sample;

            public sealed class Address { public string City { get; set; } = ""; }
            public sealed class Source
            {
                public Address Shipping { get; set; } = new();
                public string Label { get; set; } = "";
            }
            public sealed class Target
            {
                public string DisplayCity { get; set; } = "";
                public string Label { get; set; } = "";
            }

            [Mapper]
            public partial class Bad
            {
                {{attributes}}
                public partial Target Map(Source source);
            }
            """;

        var run = MapperGeneratorHarness.Run(source);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP003");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN a top-level source property excluded by [MapIgnoreSource]
    /// WHEN convention flattening would otherwise produce a target member from it
    /// THEN the excluded path MUST NOT be used and the target member MUST be reported unmapped.
    /// </summary>
    [Fact]
    public void IgnoredTopLevelSource_ShouldExcludeFlattenedPaths()
    {
        const string source = """
            using ResulTus.Mapper;
            namespace Sample;

            public sealed class Customer { public string Name { get; set; } = ""; }
            public sealed class Source
            {
                public Customer Customer { get; set; } = new();
                public string Note { get; set; } = "";
            }
            public sealed class Target
            {
                public string CustomerName { get; set; } = "";
                public string Note { get; set; } = "";
            }

            [Mapper]
            public partial class Bad
            {
                [MapIgnoreSource("Customer")]
                public partial Target Map(Source source);
            }
            """;

        var run = MapperGeneratorHarness.Run(source);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP005");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN a self-referential source type
    /// WHEN convention flattening walks one level into the cycle
    /// THEN it MUST terminate, map the direct nested property and leave deeper repeats unmapped.
    /// </summary>
    [Fact]
    public void Flattening_ShouldTerminateOnCycles()
    {
        const string source = """
            using ResulTus.Mapper;
            namespace Sample;

            public sealed class Node
            {
                public string Name { get; set; } = "";
                public Node? Parent { get; set; }
            }
            public sealed class NodeDto
            {
                public string Name { get; set; } = "";
                public string? ParentName { get; set; }
            }

            [Mapper]
            public partial class NodeMapper
            {
                public partial NodeDto Map(Node source);
            }

            public static class Probe
            {
                public static string Run(bool hasParent)
                {
                    var node = new Node { Name = "Child", Parent = hasParent ? new Node { Name = "Root" } : null };
                    var dto = new NodeMapper().Map(node);
                    return $"{dto.Name}|{dto.ParentName ?? "null"}";
                }
            }
            """;

        var run = MapperGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Run", true).Should().Be("Child|Root");
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Run", false).Should().Be("Child|null");
    }

    /// <summary>
    /// GIVEN a nested path deeper than four segments
    /// WHEN convention flattening runs
    /// THEN the too-deep path MUST NOT be used and the target member MUST be reported unmapped.
    /// </summary>
    [Fact]
    public void Flattening_ShouldStopAtFourSegments()
    {
        const string source = """
            using ResulTus.Mapper;
            namespace Sample;

            public sealed class L5 { public string E { get; set; } = ""; }
            public sealed class L4 { public L5 D { get; set; } = new(); }
            public sealed class L3 { public L4 C { get; set; } = new(); }
            public sealed class L2 { public L3 B { get; set; } = new(); }
            public sealed class L1 { public L2 A { get; set; } = new(); }
            public sealed class Source { public L1 Root { get; set; } = new(); }
            public sealed class Target { public string RootABCDE { get; set; } = ""; }

            [Mapper]
            public partial class Bad
            {
                public partial Target Map(Source source);
            }
            """;

        var run = MapperGeneratorHarness.Run(source);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP005");
        run.Sources.Should().BeEmpty();
    }

    private const string AmbiguousSource = """
        using ResulTus.Mapper;

        namespace Sample;

        public sealed class Holder1 { public string BC { get; set; } = ""; }
        public sealed class Holder2 { public string C { get; set; } = ""; }
        public sealed class AmbiguousSource
        {
            public Holder1 A { get; set; } = new();
            public Holder2 AB { get; set; } = new();
        }
        public sealed class AmbiguousTarget
        {
            public string ABC { get; set; } = "";
        }

        [Mapper]
        public partial class AmbiguousMapper
        {
            public partial AmbiguousTarget Map(AmbiguousSource source);
        }
        """;
}
