// Copyright (c) ResulTus. All rights reserved.

using System.Reflection;

namespace ResulTus.Contracts.Tests;

/// <summary>Nested contracts and collections validated by composition.</summary>
public class ContractCompositionTests
{
    private const string CompositionSource = """
        using System.Collections.Generic;
        using ResulTus;
        using ResulTus.Contracts;

        namespace Sample;

        [Contract]
        public sealed class Address
        {
            [ContractRequired]
            public string? City { get; set; }

            [ContractRequired(Message = "zip required", Code = "ZIP")]
            public string? Zip { get; set; }
        }

        [Contract]
        public sealed class OrderLine
        {
            [ContractRequired]
            public string? Sku { get; set; }

            [ContractRange(1, 100)]
            public int Quantity { get; set; }
        }

        [Contract]
        public sealed class Order
        {
            public Address? Shipping { get; set; }

            public List<OrderLine?>? Lines { get; set; }

            [ContractRequired]
            public string? Customer { get; set; }
        }

        public static class Probe
        {
            public static string Valid()
                => __ContractProbe.Describe(OrderValidator.Instance.Validate(new Order
                {
                    Customer = "Ann",
                    Shipping = new Address { City = "C", Zip = "Z" },
                    Lines = new List<OrderLine?> { new OrderLine { Sku = "S", Quantity = 1 }, null },
                }));

            public static string NestedInvalid()
                => __ContractProbe.Describe(OrderValidator.Instance.Validate(new Order
                {
                    Customer = "Ann",
                    Shipping = new Address { City = null, Zip = null },
                    Lines = new List<OrderLine?>
                    {
                        new OrderLine { Sku = "S", Quantity = 0 },
                        null,
                        new OrderLine { Sku = null, Quantity = 5 },
                    },
                }));

            public static string NullsSkipped()
                => __ContractProbe.Describe(OrderValidator.Instance.Validate(new Order
                {
                    Customer = "Ann",
                    Shipping = null,
                    Lines = null,
                }));

            public static string AllInvalid()
                => __ContractProbe.Describe(OrderValidator.Instance.Validate(new Order
                {
                    Customer = null,
                    Shipping = null,
                    Lines = null,
                }));
        }
        """;

    private const string StructCompositionSource = """
        using System.Collections.Generic;
        using ResulTus;
        using ResulTus.Contracts;

        namespace Sample;

        [Contract]
        public struct PointContract
        {
            [ContractRange(0, 10)]
            public int X { get; set; }
        }

        [Contract]
        public sealed class Holder
        {
            public PointContract Point { get; set; }

            public PointContract? OptionalPoint { get; set; }

            public List<PointContract?> Points { get; set; } = new();
        }

        public static class Probe
        {
            public static string Valid()
                => __ContractProbe.Describe(HolderValidator.Instance.Validate(new Holder
                {
                    Point = new PointContract { X = 5 },
                    OptionalPoint = null,
                    Points = new List<PointContract?> { new PointContract { X = 1 }, null },
                }));

            public static string Invalid()
                => __ContractProbe.Describe(HolderValidator.Instance.Validate(new Holder
                {
                    Point = new PointContract { X = 11 },
                    OptionalPoint = new PointContract { X = -1 },
                    Points = new List<PointContract?> { new PointContract { X = 20 }, null },
                }));

            public static string Standalone()
                => __ContractProbe.Describe(PointContractValidator.Instance.Validate(new PointContract { X = 11 }));
        }
        """;

    /// <summary>GIVEN nested objects and collections WHEN invalid THEN fields are prefixed and indexed.</summary>
    [Fact]
    public void Composition_ShouldPrefixNestedAndCollectionIssues()
    {
        var run = ContractGeneratorHarness.Run(CompositionSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        var assembly = run.Emit();

        Call(assembly, "Valid").Should().Be("ok");
        Call(assembly, "NullsSkipped").Should().Be("ok");
        Call(assembly, "AllInvalid").Should().Be("Customer:A value is required.:Contract.Required");
        Call(assembly, "NestedInvalid").Should().Be(
            "Lines[0].Quantity:The value must be between 1 and 100.:Contract.Range|"
            + "Lines[2].Sku:A value is required.:Contract.Required|"
            + "Shipping.City:A value is required.:Contract.Required|"
            + "Shipping.Zip:zip required:ZIP");
    }

    /// <summary>GIVEN value-struct contracts WHEN invalid THEN they compose as values and nullable values.</summary>
    [Fact]
    public void StructComposition_ShouldValidatePresentValuesAndSkipNull()
    {
        var run = ContractGeneratorHarness.Run(StructCompositionSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        var assembly = run.Emit();

        Call(assembly, "Valid").Should().Be("ok");
        Call(assembly, "Invalid").Should().Be(
            "OptionalPoint.X:The value must be between 0 and 10.:Contract.Range|"
            + "Point.X:The value must be between 0 and 10.:Contract.Range|"
            + "Points[0].X:The value must be between 0 and 10.:Contract.Range");
        Call(assembly, "Standalone").Should().Be("X:The value must be between 0 and 10.:Contract.Range");
    }

    private static object? Call(Assembly assembly, string methodName, params object?[] arguments)
        => ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", methodName, arguments);
}
