// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>Tests the identity and termination of recursive generated maps.</summary>
public class MapperGraphTests
{
    private const string GraphSource = """
        using System;
        using System.Collections.Generic;
        using ResulTus.Mapper;

        namespace Sample;

        public sealed record Node(string Name)
        {
            public Node? Next { get; set; }
            public List<Node> Children { get; set; } = [];
        }

        public sealed class NodeDto
        {
            public string Name { get; set; } = "";
            public NodeDto? Next { get; set; }
            public List<NodeDto> Children { get; set; } = [];
        }

        public sealed class A { public B? Child { get; set; } }
        public sealed class B { public A? Parent { get; set; } }
        public sealed class ADto { public BDto? Child { get; set; } }
        public sealed class BDto { public ADto? Parent { get; set; } }

        public sealed class Immutable { public Immutable? Next { get; set; } }
        public sealed class ImmutableDto(ImmutableDto? Next)
        {
            public ImmutableDto? Next { get; } = Next;
        }

        public sealed class InitNode { public InitNode? Next { get; set; } }
        public sealed class InitDto { public InitDto? Next { get; init; } }

        public sealed class Constructed(string Name)
        {
            public string Name { get; } = Name;
            public Constructed? Next { get; set; }
        }

        public sealed class ConstructedDto(string Name)
        {
            public string Name { get; } = Name;
            public ConstructedDto? Next { get; set; }
        }

        public sealed class Required { public string Name { get; set; } = ""; public Required? Next { get; set; } }
        public sealed class RequiredDto { public required string Name { get; init; } public RequiredDto? Next { get; set; } }

        [Mapper]
        public partial class GraphMapper
        {
            public partial NodeDto Map(Node source);
            public partial ADto MapMutual(A source);
            public partial ImmutableDto MapImmutable(Immutable source);
            public partial InitDto MapInit(InitNode source);
            public partial ConstructedDto MapConstructed(Constructed source);
            public partial RequiredDto MapRequired(Required source);
            [MapIgnoreTarget("Name")]
            public partial NodeDto MapConfigured(Node source);
        }

        public static class Probe
        {
            public static string Cycles()
            {
                var self = new Node("self");
                self.Next = self;
                self.Children.Add(self);
                var mapper = new GraphMapper();
                var dto = mapper.Map(self);
                var again = mapper.Map(self);
                var a = new A();
                a.Child = new B { Parent = a };
                var mutual = mapper.MapMutual(a);
                var constructed = new Constructed("ctor");
                constructed.Next = constructed;
                var constructedDto = mapper.MapConstructed(constructed);
                var required = new Required { Name = "required" };
                required.Next = required;
                var requiredDto = mapper.MapRequired(required);
                return $"{ReferenceEquals(dto, dto.Next)}|{ReferenceEquals(dto, dto.Children[0])}|{ReferenceEquals(dto, again)}|{ReferenceEquals(mutual, mutual.Child!.Parent)}|{constructedDto.Name}|{ReferenceEquals(constructedDto, constructedDto.Next)}|{requiredDto.Name}|{ReferenceEquals(requiredDto, requiredDto.Next)}";
            }

            public static string RepeatedReferences()
            {
                var left = new Node("leaf");
                var right = new Node("leaf") { Children = left.Children };
                var root = new Node("root") { Next = left, Children = [left, right] };
                var dto = new GraphMapper().Map(root);
                return $"{dto.Name}|{dto.Next!.Name}|{ReferenceEquals(dto.Next, dto.Children[0])}|{left == right}|{ReferenceEquals(dto.Children[0], dto.Children[1])}|{dto.Next.Next is null}";
            }

            public static bool MarkerLikeLiterals()
            {
                const string call = "/*__mapper_graph_call___Map0__*/";
                const string parameter = "/*__mapper_graph_parameter__*/";
                const string sentinel = "\0__mapper_graph_call___Map0__\0";
                var root = new Node(call) { Children = [new Node(parameter), new Node(sentinel)] };
                root.Next = root;
                var dto = new GraphMapper().Map(root);
                return dto.Name == call
                    && dto.Children[0].Name == parameter
                    && dto.Children[1].Name == sentinel
                    && ReferenceEquals(dto, dto.Next);
            }

            public static string Unsupported()
            {
                var value = new Immutable();
                value.Next = value;
                var mapper = new GraphMapper();
                var immutableRejected = false;
                try { mapper.MapImmutable(value); }
                catch (InvalidOperationException) { immutableRejected = true; }
                var init = new InitNode();
                init.Next = init;
                var initRejected = false;
                try { mapper.MapInit(init); }
                catch (InvalidOperationException) { initRejected = true; }
                var configured = new Node("name");
                configured.Next = configured;
                var configuredRejected = false;
                try { mapper.MapConfigured(configured); }
                catch (InvalidOperationException) { configuredRejected = true; }
                // A failed map cannot contaminate the next call.
                return $"{immutableRejected}|{initRejected}|{configuredRejected}|{mapper.MapImmutable(new Immutable()).Next is null}";
            }
        }
        """;

    /// <summary>GIVEN real cycles WHEN mapped THEN supported mutable targets retain graph identity.</summary>
    [Fact]
    public void Cycles_ShouldPreserveIdentityAndNotLeakAcrossCalls()
    {
        var run = MapperGeneratorHarness.Run(GraphSource);
        run.Diagnostics.Should().BeEmpty();
        // Inspect the guard before executing cyclic data; the old generator cannot safely run it.
        run.Text.Should().Contain("private sealed class __MappingGraph");
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Cycles")
            .Should().Be("True|True|False|True|ctor|True|required|True");
    }

    /// <summary>GIVEN repeated and value-equal distinct references THEN only the same reference is reused.</summary>
    [Fact]
    public void RepeatedReferences_ShouldUseReferenceIdentityAndMapAcyclicGraphs()
    {
        var run = MapperGeneratorHarness.Run(GraphSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "RepeatedReferences")
            .Should().Be("root|leaf|True|True|False|True");
    }

    /// <summary>GIVEN a cycle through a constructor or configured root THEN the map fails predictably.</summary>
    [Fact]
    public void UnsupportedCycles_ShouldThrowControlledException()
    {
        var run = MapperGeneratorHarness.Run(GraphSource);
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("Cannot map a cycle through a target");
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Unsupported")
            .Should().Be("True|True|True|True");
    }

    /// <summary>GIVEN marker-like literals THEN consumer values are preserved and no internal sentinel is emitted.</summary>
    [Fact]
    public void GraphMarkers_ShouldNotAffectConsumerLiterals()
    {
        var run = MapperGeneratorHarness.Run(GraphSource);
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().NotContain("\0");
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "MarkerLikeLiterals")
            .Should().Be(true);
    }

    /// <summary>GIVEN an acyclic helper graph THEN generated code does not allocate graph tracking state.</summary>
    [Fact]
    public void NonRecursiveMappings_ShouldNotPayGraphTrackingOverhead()
    {
        const string source = """
            using ResulTus.Mapper;
            public sealed class A { public B Child { get; set; } = new(); }
            public sealed class B { public string Value { get; set; } = ""; }
            public sealed class ADto { public BDto Child { get; set; } = new(); }
            public sealed class BDto { public string Value { get; set; } = ""; }
            [Mapper] public partial class AMapper { public partial ADto Map(A source); }
            """;

        var run = MapperGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.Text.Should().NotContain("__MappingGraph");
    }
}
