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

    /// <summary>GIVEN a constructor requiring arguments WHEN mapped in the initial fallible subset THEN a diagnostic is emitted.</summary>
    [Fact]
    public void FallibleMapping_UnsupportedConstructor_ShouldReportDiagnostic()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Input { public int Value { get; set; } }
            public sealed class Output { public Output(int value) { Value = value; } public int Value { get; } }
            [Mapper]
            public partial class Example
            {
                [MapFallible]
                public partial Result<Output> Map(Input input);
            }
            """);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP002"
            && d.GetMessage().Contains("parameterless constructor"));
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN nullable conversion input WHEN the converter accepts null THEN it observes the supplied null.</summary>
    [Fact]
    public void FallibleMapping_NullableMember_ShouldReachNullableConverter()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Input { public string? Value { get; set; } }
            public sealed class Output { public int Value { get; set; } }
            [Mapper]
            public partial class Example
            {
                [MapFallible]
                public partial Result<Output> Map(Input input);
                [MapConverter]
                private Result<int> Parse(string? input) => Result<int>.Success(input is null ? 7 : 8);
            }
            public static class Exercise
            {
                public static int Run() => new Example().Map(new Input())
                    .Match(value => value.Value, error => -1);
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Exercise", "Run")
            .Should().Be(7);
    }

    /// <summary>GIVEN a legacy mapper WHEN a fallible mapper is declared too THEN the legacy path still compiles.</summary>
    [Fact]
    public void FallibleMapping_ExistingMapping_ShouldRemainAvailable()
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
                public partial Output Map(Input input);
                [MapFallible]
                public partial Result<Output> MapResult(Input input);
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.Text.Should().Contain("partial global::Sample.Output Map(");
    }

    /// <summary>GIVEN cancellation thrown by a converter WHEN mapping THEN cancellation is propagated.</summary>
    [Fact]
    public void FallibleMapping_ConverterCancellation_ShouldPropagate()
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
                private Result<int> Parse(string input) => throw new OperationCanceledException();
            }
            public static class Exercise
            {
                public static bool Run()
                {
                    try { new Example().Map(new Input()); return false; }
                    catch (OperationCanceledException) { return true; }
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Exercise", "Run")
            .Should().Be(true);
    }

    /// <summary>GIVEN direct and fallible converters for a member WHEN mapping THEN ambiguity is diagnosed.</summary>
    [Fact]
    public void FallibleMapping_AmbiguousConverters_ShouldReportDiagnostic()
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
                public partial Result<Output> Map(Input input);
                [MapConverter]
                private Result<int> Parse(string input) => Result<int>.Success(1);
                [MapConverter]
                private int ParseDirect(string input) => 1;
            }
            """);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP006"
            && d.GetMessage().Contains("ambiguous"));
        run.Sources.Should().BeEmpty();
    }
}
