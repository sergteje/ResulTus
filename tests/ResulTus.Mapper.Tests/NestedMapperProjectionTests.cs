// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;

namespace ResulTus.Mapper.Tests;

/// <summary>Exercises inline nested DTO projections with no runtime mapping helper or query execution.</summary>
public sealed class NestedMapperProjectionTests
{
    /// <summary>Nested constructors, null guards and conditions produce structural nodes and deferred results.</summary>
    [Fact]
    public void NestedProjection_ShouldPreserveStructureAndDeferredExecution()
    {
        var run = MapperGeneratorHarness.Run("""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Linq.Expressions;
            using ResulTus.Mapper;
            namespace Sample;

            public sealed class Address
            {
                public string City { get; set; } = "";
                public int Code { get; set; }
            }
            public sealed class Envelope { public Address? Address { get; set; } }
            public sealed class Source
            {
                public Envelope? Envelope { get; set; }
                public Address? Billing { get; set; }
                public bool IncludeBilling { get; set; }
            }

            public sealed record AddressDto(string City, long Code);
            public sealed record Target
            {
                public AddressDto? Shipping { get; init; }
                public AddressDto? Billing { get; init; }
            }
            [Mapper] public partial class Mapper
            {
                [MapProperty("Envelope.Address", "Shipping")]
                [MapCondition("Billing", "IncludeBilling")]
                public partial Expression<Func<Source, Target>> Projection();
            }

            public sealed class Nodes : ExpressionVisitor
            {
                public HashSet<ExpressionType> Kinds { get; } = new();
                public int NestedConstructors { get; private set; }
                public override Expression? Visit(Expression? node)
                {
                    if (node is not null) Kinds.Add(node.NodeType);
                    return base.Visit(node);
                }
                protected override Expression VisitNew(NewExpression node)
                {
                    if (node.Type == typeof(AddressDto)) NestedConstructors++;
                    return base.VisitNew(node);
                }
            }

            public static class Probe
            {
                public static bool Run()
                {
                    var projection = new Mapper().Projection();
                    var nodes = new Nodes();
                    nodes.Visit(projection);
                    var structural = nodes.NestedConstructors == 2
                        && nodes.Kinds.Contains(ExpressionType.MemberInit)
                        && nodes.Kinds.Contains(ExpressionType.New)
                        && nodes.Kinds.Contains(ExpressionType.Convert)
                        && nodes.Kinds.Contains(ExpressionType.Conditional)
                        && nodes.Kinds.Contains(ExpressionType.AndAlso)
                        && nodes.Kinds.Contains(ExpressionType.NotEqual)
                        && nodes.Kinds.Contains(ExpressionType.MemberAccess)
                        && !nodes.Kinds.Contains(ExpressionType.Call)
                        && !nodes.Kinds.Contains(ExpressionType.Invoke)
                        && !nodes.Kinds.Contains(ExpressionType.Block);
                    var rows = new[] {
                        new Source { Envelope = new() { Address = new() { City = "A", Code = 2 } },
                            Billing = new() { City = "B", Code = 3 }, IncludeBilling = true },
                        new Source { Billing = new() { City = "Ignored" } },
                        new Source { Envelope = new(), IncludeBilling = true },
                    };
                    var enumerations = 0;
                    IEnumerable<Source> Input()
                    {
                        enumerations++;
                        foreach (var row in rows) yield return row;
                    }
                    var query = Input().AsQueryable().Select(projection);
                    var quoted = (UnaryExpression)((MethodCallExpression)query.Expression).Arguments[1];
                    var deferred = ReferenceEquals(quoted.Operand, projection) && enumerations == 0;
                    var actual = query.ToArray();
                    AddressDto? Reference(Address? value)
                        => value is null ? null : new AddressDto(value.City, value.Code);
                    var expected = rows.Select(row => new Target
                    {
                        Shipping = Reference(row.Envelope?.Address),
                        Billing = row.IncludeBilling ? Reference(row.Billing) : null,
                    }).ToArray();
                    return structural && deferred && enumerations == 1
                        && actual.SequenceEqual(expected);
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Probe", "Run").Should().Be(true);
    }

    /// <summary>A nested member can initialize a destination constructor and itself contain an initializer.</summary>
    [Fact]
    public void NestedConstructorTarget_ShouldInlineChildInitializer()
    {
        var run = MapperGeneratorHarness.Run("""
            using System;
            using System.Linq;
            using System.Linq.Expressions;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Inner { public int Value { get; set; } }
            public sealed class Source { public Inner? Detail { get; set; } }
            public sealed class DetailDto { public long Value { get; init; } }
            public sealed record Target(DetailDto? Detail);
            [Mapper] public partial class Mapper
            {
                public partial Expression<Func<Source, Target>> Projection();
            }
            public static class Probe
            {
                public static string Run()
                {
                    var rows = new[] { new Source { Detail = new() { Value = 7 } }, new Source() }
                        .AsQueryable().Select(new Mapper().Projection()).ToArray();
                    return rows[0].Detail!.Value + "|" + (rows[1].Detail is null);
                }
            }
            """);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Probe", "Run").Should().Be("7|True");
    }

    /// <summary>Unsupported nested custom conversions, unions and recursively expanded generic pairs still fail closed.</summary>
    [Theory]
    [InlineData("public sealed class A { public int Value { get; set; } } public sealed class B { public string Value { get; set; } = \"\"; }", "[MapConverter] public string Value(int value) => value.ToString();")]
    [InlineData("public sealed class A { public int Value { get; set; } public static implicit operator B(A source) => new B { Value = source.Value }; } public sealed class B { public int Value { get; set; } }", "")]
    [InlineData("[ResulTus.Union.Union] public partial class A { public int Value { get; set; } } public sealed class B { public int Value { get; set; } }", "")]
    [InlineData("public sealed class A<T> { public A<System.Collections.Generic.List<T>>? Next { get; set; } } public sealed class B<T> { public B<System.Collections.Generic.List<T>>? Next { get; set; } } public sealed class A { public A<int>? Value { get; set; } } public sealed class B { public B<int>? Value { get; set; } }", "")]
    public void NestedUnsupported_ShouldReportResultMap008(string types, string converter)
    {
        var run = MapperGeneratorHarness.Run(
            "using System; using System.Linq.Expressions; using ResulTus.Mapper; namespace Sample; "
            + types + " public sealed class Source { public A? Child { get; set; } } "
            + "public sealed class Target { public B? Child { get; set; } } "
            + "[Mapper] public partial class Mapper { " + converter
            + " public partial Expression<Func<Source, Target>> Projection(); }");

        run.Diagnostics.Should().Contain(diagnostic => diagnostic.Id == "RESULTMAP008"
            && diagnostic.Severity == DiagnosticSeverity.Error);
        run.Sources.Should().BeEmpty();
        run.ShouldCompile();
    }
}
