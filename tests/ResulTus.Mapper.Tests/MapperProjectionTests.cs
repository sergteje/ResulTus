// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;

namespace ResulTus.Mapper.Tests;

/// <summary>Projections generate structural expression trees, independently of a query provider.</summary>
public class MapperProjectionTests
{
    /// <summary>GIVEN projection, create and update declarations WHEN generated THEN the query receives the projection intact.</summary>
    [Fact]
    public void Projection_ShouldProduceStructuralTreeAndPreserveCreateAndUpdate()
    {
        var run = MapperGeneratorHarness.Run("""
            using System;
            using System.Linq;
            using System.Linq.Expressions;
            using System.Collections.Generic;
            using ResulTus.Mapper;
            namespace Sample;

            public sealed class Address { public string City { get; set; } = ""; }
            public sealed class S
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public bool IncludeName { get; set; }
                public Address? Address { get; set; }
                public string Secret => throw new InvalidOperationException();
            }
            public sealed class T
            {
                public long Id { get; set; }
                public string? City { get; set; }
                public string? Name { get; set; }
                public string Secret { get; set; } = "ignored";
            }
            public sealed class Other { public long Id { get; set; } }

            [Mapper] public partial class M
            {
                [MapProperty("Address.City", "City")]
                [MapIgnoreTarget("Secret")]
                [MapCondition("Name", "IncludeName")]
                public partial Expression<Func<S, T>> Projection();
                public partial Other Create(S source);
                public partial void Update(S source, Other target);
            }

            public sealed class Nodes : ExpressionVisitor
            {
                public HashSet<ExpressionType> Kinds { get; } = new();
                public HashSet<string> Members { get; } = new();
                public override Expression? Visit(Expression? node)
                {
                    if (node is not null) Kinds.Add(node.NodeType);
                    return base.Visit(node);
                }
                protected override Expression VisitMember(MemberExpression node)
                {
                    Members.Add(node.Member.Name);
                    return base.VisitMember(node);
                }
            }

            public static class Probe
            {
                public static string Run()
                {
                    var mapper = new M();
                    var projection = mapper.Projection();
                    var nodes = new Nodes();
                    nodes.Visit(projection);
                    var structural = nodes.Kinds.Contains(ExpressionType.MemberInit)
                        && nodes.Kinds.Contains(ExpressionType.New)
                        && nodes.Kinds.Contains(ExpressionType.Convert)
                        && nodes.Kinds.Contains(ExpressionType.Conditional)
                        && nodes.Kinds.Contains(ExpressionType.MemberAccess)
                        && nodes.Kinds.Contains(ExpressionType.Parameter)
                        && !nodes.Kinds.Contains(ExpressionType.Call)
                        && !nodes.Kinds.Contains(ExpressionType.Invoke)
                        && !nodes.Members.Contains("Secret");
                    var input = new[] {
                        new S { Id = 2, Name = "Ana", IncludeName = true, Address = new Address { City = "Zaragoza" } },
                        new S { Id = 3, Name = "Luis" }
                    };
                    var query = input.AsQueryable().Select(projection);
                    var quoted = (UnaryExpression)((MethodCallExpression)query.Expression).Arguments[1];
                    var rows = query.ToArray();
                    var target = mapper.Create(input[0]);
                    mapper.Update(input[1], target);
                    return string.Join("|", structural, ReferenceEquals(quoted.Operand, projection),
                        rows[0].Id, rows[0].City, rows[0].Name, rows[0].Secret,
                        rows[1].Id, rows[1].City is null, rows[1].Name is null, target.Id);
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Probe", "Run")
            .Should().Be("True|True|2|Zaragoza|Ana|ignored|3|True|True|3");
    }

    /// <summary>GIVEN constructor target and explicit flattened nullable value WHEN projected THEN null becomes the target default.</summary>
    [Fact]
    public void Projection_ShouldSupportConstructorAndNullableFlattening()
    {
        var run = MapperGeneratorHarness.Run("""
            using System;
            using System.Linq;
            using System.Linq.Expressions;
            using ResulTus.Mapper;
            namespace Sample;
            public struct Detail { public int Amount { get; set; } }
            public sealed class S { public Detail? Detail { get; set; } }
            public sealed record T(long? Amount);
            [Mapper] public partial class M
            {
                [MapProperty("Detail.Amount", "Amount")]
                public partial Expression<Func<S, T>> Projection();
            }

            public static class Probe
            {
                public static string Run()
                {
                    var rows = new[] { new S { Detail = new Detail { Amount = 8 } }, new S() }
                        .AsQueryable().Select(new M().Projection()).ToArray();
                    return string.Join("|", rows[0].Amount, rows[1].Amount is null);
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Probe", "Run").Should().Be("8|True");
    }

    /// <summary>GIVEN unsupported projection conversions WHEN generated THEN a targeted diagnostic replaces invalid generated code.</summary>
    [Theory]
    [InlineData("public sealed class S { public int Value { get; set; } } public sealed class T { public string Value { get; set; } = \"\"; }", "[MapConverter] public string Value(int value) => value.ToString();")]
    [InlineData("public sealed class S { public S? Next { get; set; } } public sealed class T { public T? Next { get; set; } }", "")]
    [InlineData("public sealed class S { public S? Next { get; set; } } public sealed class T { public S? Next { get; set; } }", "")]
    [InlineData("public sealed class S { public int[] Values { get; set; } = []; } public sealed class T { public int[] Values { get; set; } = []; }", "")]
    public void UnsupportedProjection_ShouldReportResultMap008(string types, string converter)
    {
        var run = MapperGeneratorHarness.Run(
            "using System; using System.Linq.Expressions; using ResulTus.Mapper; namespace Sample; "
            + types + " [Mapper] public partial class M { " + converter
            + " public partial Expression<Func<S, T>> Projection(); }");

        run.Diagnostics.Should().Contain(diagnostic => diagnostic.Id == "RESULTMAP008"
            && diagnostic.Severity == DiagnosticSeverity.Error);
        run.Sources.Should().BeEmpty();
    }
}
