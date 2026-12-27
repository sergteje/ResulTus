// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>Behavioral contract for opt-in generated fallible creation mappings.</summary>
public class MapperFallibleTests
{
    /// <summary>GIVEN two fallible conversions WHEN the first fails THEN the second converter and constructor are not called.</summary>
    [Fact]
    public void FallibleMapping_FirstFailure_ShouldShortCircuitBeforeConstruction()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Input { public string First { get; set; } = ""; public string Second { get; set; } = ""; }
            public sealed class Output
            {
                public Output() { Counters.Constructions++; }
                public int First { get; set; }
                public int Second { get; set; }
            }
            public static class Counters { public static int Calls; public static int Constructions; }
            [Mapper]
            public partial class Example
            {
                [MapFallible]
                public partial Result<Output> Map(Input input);
                [MapConverter]
                private Result<int> Parse(string input)
                {
                    Counters.Calls++;
                    return int.TryParse(input, out var value)
                        ? Result<int>.Success(value)
                        : Result<int>.Failure(Error.Validation("INVALID_NUMBER"));
                }
            }
            public static class Exercise
            {
                public static string Run()
                {
                    var result = new Example().Map(new Input { First = "bad", Second = "2" });
                    return result.Match(_ => "success", error => error.Code)
                        + ":" + Counters.Calls + ":" + Counters.Constructions;
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Exercise", "Run")
            .Should().Be("INVALID_NUMBER:1:0");
    }

    /// <summary>GIVEN successful conversions WHEN mapping THEN every converter runs once and the destination is built afterwards.</summary>
    [Fact]
    public void FallibleMapping_Success_ShouldConvertOnceAndConstructAfterwards()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Input { public string First { get; set; } = ""; public string Second { get; set; } = ""; }
            public sealed class Output
            {
                public Output() { Counters.CallsAtConstruction = Counters.Calls; }
                public int First { get; set; }
                public int Second { get; set; }
            }
            public static class Counters { public static int Calls; public static int CallsAtConstruction; }
            [Mapper]
            public partial class Example
            {
                [MapFallible]
                public partial Result<Output> Map(Input input);
                [MapConverter]
                private Result<int> Parse(string input)
                {
                    Counters.Calls++;
                    return Result<int>.Success(int.Parse(input));
                }
            }
            public static class Exercise
            {
                public static string Run()
                {
                    var result = new Example().Map(new Input { First = "1", Second = "2" });
                    return result.Match(value => value.First + ":" + value.Second, error => error.Code)
                        + ":" + Counters.Calls + ":" + Counters.CallsAtConstruction;
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Exercise", "Run")
            .Should().Be("1:2:2:2");
    }

    /// <summary>GIVEN a typed error WHEN its converter fails THEN the original typed error is preserved.</summary>
    [Fact]
    public void FallibleMapping_TypedError_ShouldPreserveError()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Input { public string Value { get; set; } = ""; }
            public sealed class Output { public int Value { get; set; } }
            [Mapper]
            public partial class Example
            {
                [MapFallible]
                public partial Result<Output, string> Map(Input input);
                [MapConverter]
                private Result<int, string> Parse(string input) => Result<int, string>.Failure("original");
            }
            public static class Exercise
            {
                public static string Run() => new Example().Map(new Input())
                    .Match(_ => "success", error => error);
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Exercise", "Run")
            .Should().Be("original");
    }

    /// <summary>GIVEN a converter throwing WHEN mapping THEN the original exception propagates.</summary>
    [Fact]
    public void FallibleMapping_ConverterException_ShouldPropagate()
    {
        var run = MapperGeneratorHarness.Run("""
            using System;
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Input { public string Value { get; set; } = ""; }
            public sealed class Output { public int Value { get; set; } }
            [Mapper]
            public partial class Example
            {
                [MapFallible]
                public partial Result<Output> Map(Input input);
                [MapConverter]
                private Result<int> Parse(string input) => throw new InvalidOperationException("original");
            }
            public static class Exercise
            {
                public static string Run()
                {
                    try { new Example().Map(new Input()); return "swallowed"; }
                    catch (InvalidOperationException exception) { return exception.Message; }
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Exercise", "Run")
            .Should().Be("original");
    }

    /// <summary>GIVEN a converter for a different error tier WHEN mapping THEN a diagnostic is emitted.</summary>
    [Fact]
    public void FallibleMapping_IncompatibleErrors_ShouldReportDiagnostic()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Input { public string Value { get; set; } = ""; }
            public sealed class Output { public int Value { get; set; } }
            [Mapper]
            public partial class Example
            {
                [MapFallible]
                public partial Result<Output, string> Map(Input input);
                [MapConverter]
                private Result<int> Parse(string input) => Result<int>.Success(1);
            }
            """);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP006"
            && d.GetMessage().Contains("incompatible"));
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN a configured fallible mapping WHEN the shape is unsupported THEN the generator diagnoses it.</summary>
    [Fact]
    public void FallibleMapping_UnsupportedConfiguration_ShouldReportDiagnostic()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Input { public int Value { get; set; } }
            public sealed class Output { public int Value { get; set; } }
            [Mapper]
            public partial class Example
            {
                [MapFallible, MapIgnoreTarget("Value")]
                public partial Result<Output> Map(Input input);
            }
            """);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP003"
            && d.GetMessage().Contains("configuration"));
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN a null source WHEN a fallible mapping is invoked THEN argument validation is preserved.</summary>
    [Fact]
    public void FallibleMapping_NullSource_ShouldThrowArgumentNullException()
    {
        var run = MapperGeneratorHarness.Run("""
            using System;
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Input { public int Value { get; set; } }
            public sealed class Output { public int Value { get; set; } }
            [Mapper]
            public partial class Example
            {
                [MapFallible]
                public partial Result<Output> Map(Input input);
            }
            public static class Exercise
            {
                public static string Run()
                {
                    try { new Example().Map(null!); return "swallowed"; }
                    catch (ArgumentNullException exception) { return exception.ParamName ?? ""; }
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Exercise", "Run")
            .Should().Be("input");
    }
}
