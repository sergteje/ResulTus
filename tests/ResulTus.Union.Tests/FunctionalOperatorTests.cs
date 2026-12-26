// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Union.Tests;

/// <summary>Contracts of the additional functional operators.</summary>
public class FunctionalOperatorTests
{
    /// <summary>GIVEN all pairs of option states WHEN zipped THEN both must be present.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Zip_ShouldRequireBothValues(bool hasFirst, bool hasSecond)
    {
        Option<string?> first = hasFirst ? Option<string?>.Some(null) : default;
        Option<int> second = hasSecond ? Option<int>.Some(5) : default;
        var calls = 0;
        var pair = first.Zip(second);
        var selected = first.Zip(second, (a, b) =>
        {
            calls++;
            return a is null ? b : -1;
        });
        pair.Should().Be(hasFirst && hasSecond ? Option<(string?, int)>.Some((null, 5)) : default);
        selected.Should().Be(hasFirst && hasSecond ? Option<int>.Some(5) : default);
        calls.Should().Be(hasFirst && hasSecond ? 1 : 0);
    }

    /// <summary>GIVEN present and absent options WHEN falling back THEN only absence invokes callbacks.</summary>
    [Fact]
    public void LazyFallback_ShouldPreserveSomeNull()
    {
        var calls = 0;
        string? Value() { calls++; return "fallback"; }
        Option<string?> Alternative() { calls++; return Option<string?>.Some("alternative"); }
        var some = Option<string?>.Some(null);
        some.GetValueOrElse(Value).Should().BeNull();
        some.OrElse(Alternative).Should().Be(some);
        calls.Should().Be(0);
        Option<string?>.None.GetValueOrElse(Value).Should().Be("fallback");
        Option<string?>.None.OrElse(Alternative).Should().Be(Option<string?>.Some("alternative"));
        Option<string?>.None.OrElse(static () => default).IsNone.Should().BeTrue();
        calls.Should().Be(2);
    }

    /// <summary>GIVEN invalid callbacks WHEN operators are invoked THEN validation is unconditional.</summary>
    [Fact]
    public void Operators_ShouldRejectNullCallbacks()
    {
        FluentActions.Invoking(() => Option<int>.None.Zip<int, int>(default, null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => Option<int>.Some(1).GetValueOrElse(null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => Option<int>.Some(1).OrElse(null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => Either<int, int>.Right(1).BiMap<int, int>(null!, static x => x)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => Either<int, int>.Left(1).BiMap<int, int>(static x => x, null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => Union<int, int>.Second(1).BiMap<int, int>(null!, static x => x)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => Union<int, int>.First(1).BiMap<int, int>(static x => x, null!)).Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN same-type alternatives WHEN mapping THEN the selected branch alone runs.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BiMap_ShouldPreserveDiscriminantsAndCompose(bool second)
    {
        Either<int, int> either = second ? Either<int, int>.Right(0) : default;
        Union<int, int> union = second ? Union<int, int>.Second(0) : default;
        var left = 0;
        var right = 0;
        string MapLeft(int value) { left++; return (value + 1).ToString(); }
        string MapRight(int value) { right++; return (value + 2).ToString(); }
        either.BiMap(MapLeft, MapRight).Should().Be(second ? Either<string, string>.Right("2") : Either<string, string>.Left("1"));
        union.BiMap(MapLeft, MapRight).Should().Be(second ? Union<string, string>.Second("2") : Union<string, string>.First("1"));
        left.Should().Be(second ? 0 : 2);
        right.Should().Be(second ? 2 : 0);
        either.BiMap(static x => x, static x => x).Should().Be(either);
        union.BiMap(static x => x, static x => x).Should().Be(union);
        either.BiMap(static x => x + 1, static x => x + 2).BiMap(static x => x * 2, static x => x * 3)
            .Should().Be(either.BiMap(static x => (x + 1) * 2, static x => (x + 2) * 3));
        union.BiMap(static x => x + 1, static x => x + 2).BiMap(static x => x * 2, static x => x * 3)
            .Should().Be(union.BiMap(static x => (x + 1) * 2, static x => (x + 2) * 3));
    }

    /// <summary>GIVEN static callbacks WHEN running both branches THEN operators allocate no heap memory.</summary>
    [Fact]
    public void FunctionalOperators_ShouldNotAllocate()
    {
        Consume();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var total = Consume();
        var after = GC.GetAllocatedBytesForCurrentThread();
        total.Should().Be(26);
        (after - before).Should().Be(0);
    }

    private static int Consume()
    {
        var some = Option<int>.Some(2);
        var none = Option<int>.None;
        var pair = some.Zip(some);
        var zipped = some.Zip(some, static (a, b) => a + b);
        var empty = none.Zip(some, static (a, b) => a + b);
        pair.TryGetValue(out var values);
        return values.Item1 + values.Item2 + zipped.GetValueOr(0) + empty.GetValueOr(0)
            + some.GetValueOrElse(static () => 10) + none.GetValueOrElse(static () => 5)
            + some.OrElse(static () => default).GetValueOr(0)
            + none.OrElse(static () => Option<int>.Some(3)).GetValueOr(0)
            + Either<int, int>.Left(1).BiMap(static x => x + 1, static x => x + 1).Match(static x => x, static x => x)
            + Either<int, string>.Right("x").BiMap(static x => x, static x => x.Length).Match(static x => x, static x => x)
            + Union<int, int>.First(1).BiMap(static x => x + 1, static x => x).Match(static x => x, static x => x)
            + Union<int, string>.Second("x").BiMap(static x => x, static x => x.Length).Match(static x => x, static x => x);
    }
}
