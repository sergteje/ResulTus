// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>Exhaustive, explicitly declared generated union mappings.</summary>
public class UnionVariantMappingTests
{
    private const string Source = """
        using System;
        using ResulTus;
        using ResulTus.Mapper;
        using ResulTus.Union;

        public partial class Envelope<T>
        {
            [Union]
            public partial record Input
            {
                public sealed record First(T? Value);
                public sealed record Second(int Value);
            }
            [Union]
            public partial record Output
            {
                public sealed record Number(int Value);
                public sealed record Text(T? Value);
            }
        }

        [Mapper]
        public partial class Example
        {
            public int Calls { get; private set; }
            public partial Envelope<string>.Output Map(Envelope<string>.Input source);
            [MapConverter]
            private Envelope<string>.Output.Text ConvertFirst(Envelope<string>.Input.First value)
            {
                Calls++;
                return new(value.Value);
            }
            [MapConverter]
            private Envelope<string>.Output.Number ConvertSecond(Envelope<string>.Input.Second value)
            {
                Calls++;
                return new(value.Value + 1);
            }

            public static string Check()
            {
                var mapper = new Example();
                var first = mapper.Map(new Envelope<string>.Input.First(null));
                var second = mapper.Map(new Envelope<string>.Input.Second(41));
                return $"{first.Match(onNumber: _ => "wrong", onText: text => text.Value ?? "null")}:"
                    + $"{second.Match(onNumber: number => number.Value.ToString(), onText: _ => "wrong")}:{mapper.Calls}";
            }
        }
        """;

    /// <summary>GIVEN opposite variant ordering and closed nested generics WHEN mapped THEN only each active converter executes.</summary>
    [Fact]
    public void GivenNestedGenericUnion_WhenMapped_ThenOnlyActiveConverterRuns()
    {
        var run = MapperGeneratorHarness.Run(Source, withUnion: true);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Example", "Check").Should().Be("null:42:2");
    }

    /// <summary>GIVEN an incomplete declaration WHEN generated THEN the missing branch is diagnosed.</summary>
    [Fact]
    public void GivenMissingConverter_WhenGenerated_ThenReportsDiagnostic()
    {
        var source = Source.Replace("[MapConverter]\n    private Envelope<string>.Output.Number", "private Envelope<string>.Output.Number");
        var run = MapperGeneratorHarness.Run(source, withUnion: true);
        run.Diagnostics.Should().Contain(diagnostic => diagnostic.Id == "RESULTMAP006");
    }

    /// <summary>GIVEN two targets for the same variant WHEN generated THEN ambiguity is diagnosed.</summary>
    [Fact]
    public void GivenAmbiguousConverter_WhenGenerated_ThenReportsDiagnostic()
    {
        var source = Source.Replace("    public static string Check()", """
                [MapConverter]
                private Envelope<string>.Output.Number Ambiguous(Envelope<string>.Input.First value) => new(0);
                public static string Check()
            """);
        var run = MapperGeneratorHarness.Run(source, withUnion: true);
        run.Diagnostics.Should().Contain(diagnostic => diagnostic.Id == "RESULTMAP006");
    }

    /// <summary>GIVEN a converter returning an unrelated type WHEN generated THEN the wrong target is diagnosed.</summary>
    [Fact]
    public void GivenWrongTarget_WhenGenerated_ThenReportsDiagnostic()
    {
        var source = Source.Replace("private Envelope<string>.Output.Number ConvertSecond", "private Envelope<int>.Output.Number ConvertSecond");
        var run = MapperGeneratorHarness.Run(source, withUnion: true);
        run.Diagnostics.Should().Contain(diagnostic => diagnostic.Id == "RESULTMAP006");
    }

    /// <summary>GIVEN a whole-wrapper converter and explicit variant converters WHEN generated THEN the conflict is diagnosed.</summary>
    [Fact]
    public void GivenWholeUnionConverter_WhenGenerated_ThenReportsConflict()
    {
        var source = Source.Replace("    public static string Check()", """
                [MapConverter]
                private Envelope<string>.Output Whole(Envelope<string>.Input value) => new Envelope<string>.Output.Number(0);
                public static string Check()
            """);
        var run = MapperGeneratorHarness.Run(source, withUnion: true);
        run.Diagnostics.Should().Contain(diagnostic => diagnostic.Id == "RESULTMAP006");
    }

    /// <summary>GIVEN a fallible branch WHEN it fails or throws THEN the exact error or exception survives.</summary>
    [Fact]
    public void GivenFallibleUnion_WhenMapped_ThenErrorAndExceptionArePreserved()
    {
        var source = """
            using System;
            using ResulTus;
            using ResulTus.Mapper;
            using ResulTus.Union;
            [Union]
            public partial record Input
            {
                public sealed record First(int Value);
                public sealed record Second(int Value);
            }
            [Union]
            public partial record Output
            {
                public sealed record Number(int Value);
                public sealed record Text(string Value);
            }
            public sealed record Failure(int Code);
            [Mapper]
            public partial class Example
            {
                public int Calls { get; private set; }
                [MapFallible]
                public partial Result<Output, Failure> Map(Input source);
                [MapConverter]
                private Result<Output.Number, Failure> First(Input.First value)
                {
                    Calls++;
                    if (value.Value == 0) return Result<Output.Number, Failure>.Failure(new Failure(17));
                    if (value.Value < 0) throw new OperationCanceledException();
                    return Result<Output.Number, Failure>.Success(new Output.Number(value.Value));
                }
                [MapConverter]
                private Output.Text Second(Input.Second value)
                {
                    Calls++;
                    return new(value.Value.ToString());
                }
                public static string Check()
                {
                    var mapper = new Example();
                    var failed = mapper.Map(new Input.First(0)).Match(_ => -1, error => error.Code);
                    var success = mapper.Map(new Input.Second(42)).Match(
                        output => output.Match(number => number.Value.ToString(), text => text.Value), _ => "wrong");
                    bool canceled = false;
                    try { mapper.Map(new Input.First(-1)); }
                    catch (OperationCanceledException) { canceled = true; }
                    return $"{failed}:{success}:{canceled}:{mapper.Calls}";
                }
            }
            """;
        var run = MapperGeneratorHarness.Run(source, withUnion: true);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Example", "Check").Should().Be("17:42:True:3");
    }
}
