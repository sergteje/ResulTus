// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper.Tests;

/// <summary>Option and Either interoperability, recognized through ResulTus.Union metadata.</summary>
public class MapperUnionTests
{
    private const string OptionSource = """
        using ResulTus.Mapper;
        using ResulTus.Union;

        namespace Sample;

        public sealed class Line
        {
            public string Sku { get; set; } = "";
        }

        public sealed class LineDto
        {
            public string Sku { get; set; } = "";
        }

        public sealed class Carrier
        {
            public Option<Line> Primary { get; set; }
            public Option<int> Count { get; set; }
            public int? MissingCount { get; set; }
            public string? Note { get; set; }
            public int RawCount { get; set; }
        }

        public sealed class CarrierDto
        {
            public Option<LineDto> Primary { get; set; }
            public Option<long> Count { get; set; }
            public int? WrappedCount { get; set; }
            public Option<string> NoteOption { get; set; }
            public Option<int> RawCountOption { get; set; }
        }

        [Mapper]
        public partial class CarrierMapper
        {
            [MapProperty("MissingCount", "WrappedCount")]
            [MapProperty("Note", "NoteOption")]
            [MapProperty("RawCount", "RawCountOption")]
            public partial CarrierDto ToDto(Carrier source);
        }

        public static class Probe
        {
            public static string Options()
            {
                var mapper = new CarrierMapper();
                var some = mapper.ToDto(new Carrier
                {
                    Primary = Option<Line>.Some(new Line { Sku = "A" }),
                    Count = Option<int>.Some(3),
                    MissingCount = 9,
                    Note = "hello",
                    RawCount = 4,
                });
                var none = mapper.ToDto(new Carrier
                {
                    Primary = Option<Line>.None,
                    Count = Option<int>.None,
                    MissingCount = null,
                    Note = null,
                    RawCount = 0,
                });
                return string.Join("|",
                    some.Primary.IsSome,
                    some.Primary.GetValueOrDefault()!.Sku,
                    some.Count.IsSome,
                    some.Count.GetValueOrDefault(),
                    some.WrappedCount,
                    some.NoteOption.IsSome,
                    some.NoteOption.GetValueOrDefault(),
                    some.RawCountOption.IsSome,
                    some.RawCountOption.GetValueOrDefault(),
                    none.Primary.IsNone,
                    none.Count.IsNone,
                    none.WrappedCount is null ? "null" : "set",
                    none.NoteOption.IsNone);
            }
        }
        """;

    /// <summary>GIVEN Option properties WHEN mapped THEN payloads convert and None/null round-trip as declared.</summary>
    [Fact]
    public void Options_ShouldMapPayloadsAndAbsence()
    {
        var run = MapperGeneratorHarness.Run(OptionSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Options")
            .Should().Be("True|A|True|3|9|True|hello|True|4|True|True|null|True");
    }

    private const string UnwrapSource = """
        using ResulTus.Mapper;
        using ResulTus.Union;

        namespace Sample;

        public sealed class Wrapper
        {
            public Option<int> Value { get; set; }
        }

        public sealed class WrapperDto
        {
            public int? Value { get; set; }
        }

        [Mapper]
        public partial class WrapperMapper
        {
            public partial WrapperDto ToDto(Wrapper source);
        }

        public static class Probe
        {
            public static string Unwrap()
            {
                var mapper = new WrapperMapper();
                var some = mapper.ToDto(new Wrapper { Value = Option<int>.Some(5) });
                var none = mapper.ToDto(new Wrapper { Value = Option<int>.None });
                return string.Join("|", some.Value, none.Value is null ? "null" : "set");
            }
        }
        """;

    /// <summary>GIVEN Option when the target is nullable THEN Some unwraps and None maps to null.</summary>
    [Fact]
    public void Option_ShouldUnwrapToNullableTarget()
    {
        var run = MapperGeneratorHarness.Run(UnwrapSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Unwrap")
            .Should().Be("5|null");
    }

    private const string EitherSource = """
        using ResulTus.Mapper;
        using ResulTus.Union;

        namespace Sample;

        public sealed class Line
        {
            public string Sku { get; set; } = "";
        }

        public sealed class LineDto
        {
            public string Sku { get; set; } = "";
        }

        public sealed class Input
        {
            public Either<int, Line> Result { get; set; }
        }

        public sealed class InputDto
        {
            public Either<long, LineDto> Result { get; set; }
        }

        [Mapper]
        public partial class InputMapper
        {
            public partial InputDto ToDto(Input source);
        }

        public static class Probe
        {
            public static string Sides()
            {
                var mapper = new InputMapper();
                var left = mapper.ToDto(new Input { Result = Either<int, Line>.Left(4) });
                var right = mapper.ToDto(new Input
                {
                    Result = Either<int, Line>.Right(new Line { Sku = "B" }),
                });
                left.Result.TryGetLeft(out var leftValue);
                right.Result.TryGetRight(out var rightValue);
                return string.Join("|",
                    left.Result.IsLeft,
                    leftValue,
                    right.Result.IsRight,
                    rightValue!.Sku);
            }
        }
        """;

    /// <summary>GIVEN Either properties WHEN mapped THEN the active side and payloads are converted.</summary>
    [Fact]
    public void Either_ShouldMapBothSides()
    {
        var run = MapperGeneratorHarness.Run(EitherSource);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();

        MapperGeneratorHarness.InvokeStatic(assembly, "Sample.Probe", "Sides")
            .Should().Be("True|4|True|B");
    }
}
