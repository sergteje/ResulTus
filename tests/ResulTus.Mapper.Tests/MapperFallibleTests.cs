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
                [MapFallible, MapIgnoreTarget("Missing")]
                public partial Result<Output> Map(Input input);
            }
            """);

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP003"
            && d.GetMessage().Contains("exclusion"));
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

    /// <summary>GIVEN a constructor with an unmatched parameter WHEN mapping THEN a diagnostic is emitted.</summary>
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

        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP005"
            && d.GetMessage().Contains("constructor"));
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

    /// <summary>GIVEN constructor and property conversions WHEN the latter fails THEN no destination is constructed.</summary>
    [Fact]
    public void FallibleMapping_ConstructorAndProperty_ShouldConvertBeforeConstruction()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Input { public string First { get; set; } = ""; public string Second { get; set; } = ""; }
            public sealed class Output
            {
                public Output(int First) { this.First = First; Counters.Constructed++; }
                public int First { get; }
                public int Second { get; init; }
            }
            public static class Counters { public static string Calls = ""; public static int Constructed; }
            [Mapper]
            public partial class Example
            {
                [MapFallible]
                public partial Result<Output, string> Map(Input input);
                [MapConverter]
                private Result<int, string> Parse(string input)
                {
                    Counters.Calls += input;
                    return int.TryParse(input, out int value)
                        ? Result<int, string>.Success(value) : Result<int, string>.Failure("invalid");
                }
            }
            public static class Exercise
            {
                public static string Run()
                {
                    var mapper = new Example();
                    var failed = mapper.Map(new Input { First = "1", Second = "x" });
                    var failure = failed.Match(_ => "unexpected", error => error);
                    var before = Counters.Constructed;
                    var good = mapper.Map(new Input { First = "2", Second = "3" });
                    return failure + ":" + before + ":" + good.Match(x => x.First + x.Second, _ => -1)
                        + ":" + Counters.Calls + ":" + Counters.Constructed;
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Exercise", "Run")
            .Should().Be("invalid:0:5:1x23:1");
    }

    /// <summary>GIVEN renamed and flattened paths WHEN mapping THEN ignored members retain defaults.</summary>
    [Fact]
    public void FallibleMapping_ConfiguredPaths_ShouldHonorExplicitAndStrictCoverage()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Nested { public string Text { get; set; } = ""; public string Other { get; set; } = ""; }
            public sealed class Input { public Nested Inner { get; set; } = new(); public int Extra { get; set; } }
            public sealed class Output { public int Value { get; set; } public int InnerOther { get; set; } public int Ignored { get; set; } = 8; }
            [Mapper]
            public partial class Example
            {
                [MapFallible, MapProperty("Inner.Text", "Value"), MapIgnoreSource("Extra"), MapIgnoreTarget("Ignored"), MapStrictSource(true)]
                public partial Result<Output> Map(Input input);
                [MapConverter]
                private Result<int> Parse(string input) => Result<int>.Success(int.Parse(input));
            }
            public static class Exercise
            {
                public static int Run() => new Example().Map(new Input { Inner = new Nested { Text = "1", Other = "2" } })
                    .Match(value => value.Value + value.InnerOther + value.Ignored, _ => -1);
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Exercise", "Run").Should().Be(11);
    }

    /// <summary>GIVEN a nullable intermediate WHEN mapping a flattened path THEN the missing-path policy is diagnosed.</summary>
    [Fact]
    public void FallibleMapping_NullablePath_ShouldReportDiagnostic()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public sealed class Nested { public string Text { get; set; } = ""; }
            public sealed class Input { public Nested? Inner { get; set; } }
            public sealed class Output { public int InnerText { get; set; } }
            [Mapper]
            public partial class Example
            {
                [MapFallible]
                public partial Result<Output> Map(Input input);
                [MapConverter]
                private Result<int> Parse(string input) => Result<int>.Success(int.Parse(input));
            }
            """);
        run.Diagnostics.Should().Contain(d => d.Id == "RESULTMAP003" && d.GetMessage().Contains("nullable intermediate"));
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN a null leaf and a non-null converter parameter WHEN mapping THEN the converter is not invoked.</summary>
    [Fact]
    public void FallibleMapping_NullNonNullableArgument_ShouldThrowBeforeConverter()
    {
        var run = MapperGeneratorHarness.Run("""
            using System;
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
                private Result<int> Parse(string input) => throw new Exception("converter invoked");
            }
            public static class Exercise
            {
                public static string Run()
                {
                    try { new Example().Map(new Input()); return "swallowed"; }
                    catch (InvalidOperationException) { return "rejected"; }
                }
            }
            """);
        run.Diagnostics.Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Exercise", "Run").Should().Be("rejected");
    }

    /// <summary>GIVEN mixed Result, ordinary and identity conversions WHEN mapping THEN every source is read once before construction.</summary>
    [Fact]
    public void FallibleMapping_MixedConversions_ShouldEvaluateOnceAndPreserveValues()
    {
        var run = MapperGeneratorHarness.Run("""
            using ResulTus;
            using ResulTus.Mapper;
            namespace Sample;
            public static class Counters
            {
                public static int Reads;
                public static int Conversions;
                public static string AtConstruction = "";
            }
            public sealed class Input
            {
                public int Count { get { Counters.Reads++; return 3; } }
                public string Quantity { get { Counters.Reads++; return "7"; } }
                public string Price { get { Counters.Reads++; return "42"; } }
                public string Caption { get { Counters.Reads++; return "ready"; } }
            }
            public sealed class Output
            {
                public Output() => Counters.AtConstruction = Counters.Reads + ":" + Counters.Conversions;
                public int Count { get; set; }
                public int Quantity { get; set; }
                public long Price { get; set; }
                public string Caption { get; set; } = "";
            }
            [Mapper]
            public partial class Example
            {
                [MapFallible]
                public partial Result<Output> Map(Input input);
                [MapConverter]
                private Result<int> ParseQuantity(string input)
                {
                    Counters.Conversions++;
                    return Result<int>.Success(int.Parse(input));
                }
                [MapConverter]
                private long ParsePrice(string input)
                {
                    Counters.Conversions++;
                    return long.Parse(input);
                }
                [MapConverter]
                private string? NormalizeCaption(string input)
                {
                    Counters.Conversions++;
                    return input;
                }
            }
            public static class Exercise
            {
                public static string Run()
                {
                    var result = new Example().Map(new Input());
                    return result.Match(value => value.Count + ":" + value.Quantity + ":" + value.Price + ":" + value.Caption,
                        error => error.Code) + ":" + Counters.Reads + ":" + Counters.Conversions + ":" + Counters.AtConstruction;
                }
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        MapperGeneratorHarness.InvokeStatic(run.Emit(), "Sample.Exercise", "Run")
            .Should().Be("3:7:42:ready:4:3:4:3");
    }

}
