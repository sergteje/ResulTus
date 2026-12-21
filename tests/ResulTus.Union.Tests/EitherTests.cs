// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Union.Tests;

/// <summary>Contracts of <see cref="Either{TLeft, TRight}"/>.</summary>
public class EitherTests
{
    /// <summary>GIVEN no value WHEN read as an either THEN it is a default Left.</summary>
    [Fact]
    public void Default_ShouldBeLeft()
    {
        var either = default(Either<int, string>);

        either.IsLeft.Should().BeTrue();
        either.IsRight.Should().BeFalse();
        either.TryGetLeft(out var left).Should().BeTrue();
        left.Should().Be(0);
        either.TryGetRight(out _).Should().BeFalse();
        either.Match(static v => $"left:{v}", static v => $"right:{v}").Should().Be("left:0");
        either.Should().Be(Either<int, string>.Left(0));
    }

    /// <summary>GIVEN each factory WHEN read THEN the matching state and value are observed.</summary>
    [Fact]
    public void LeftAndRight_ShouldCarryTheirSide()
    {
        var left = Either<int, string>.Left(7);
        var right = Either<int, string>.Right("ok");

        left.IsLeft.Should().BeTrue();
        left.IsRight.Should().BeFalse();
        left.TryGetLeft(out var leftValue).Should().BeTrue();
        leftValue.Should().Be(7);
        left.TryGetRight(out _).Should().BeFalse();
        left.Match(static v => $"left:{v}", static v => $"right:{v}").Should().Be("left:7");

        right.IsLeft.Should().BeFalse();
        right.IsRight.Should().BeTrue();
        right.TryGetLeft(out _).Should().BeFalse();
        right.TryGetRight(out var rightValue).Should().BeTrue();
        rightValue.Should().Be("ok");
        right.Match(static v => $"left:{v}", static v => $"right:{v}").Should().Be("right:ok");
    }

    /// <summary>GIVEN an either WHEN Match receives a null callback THEN it throws.</summary>
    [Fact]
    public void Match_ShouldRejectNullCallbacks()
    {
        var either = Either<int, string>.Left(1);

        FluentActions.Invoking(() => either.Match<string>(null!, static _ => "right"))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => either.Match<string>(static _ => "left", null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN each side WHEN mapped THEN only the matching side transforms.</summary>
    [Fact]
    public void Map_ShouldTransformRightAndLeaveLeft()
    {
        var calls = 0;

        Either<int, string>.Right("a").Map(value =>
        {
            calls++;
            return value + "!";
        }).Should().Be(Either<int, string>.Right("a!"));

        Either<int, string>.Left(1).Map<string>(value =>
        {
            calls++;
            return value + "!";
        }).Should().Be(Either<int, string>.Left(1));
        calls.Should().Be(1);

        FluentActions.Invoking(() => Either<int, string>.Right("a").Map<int>(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN each side WHEN MapLeft runs THEN only the left side transforms.</summary>
    [Fact]
    public void MapLeft_ShouldTransformLeftAndLeaveRight()
    {
        var calls = 0;

        Either<int, string>.Left(1).MapLeft(value =>
        {
            calls++;
            return value + 10;
        }).Should().Be(Either<int, string>.Left(11));

        Either<int, string>.Right("a").MapLeft(value =>
        {
            calls++;
            return value + 10;
        }).Should().Be(Either<int, string>.Right("a"));
        calls.Should().Be(1);

        FluentActions.Invoking(() => Either<int, string>.Left(1).MapLeft<string>(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN each side WHEN Bind runs THEN only the right side continues.</summary>
    [Fact]
    public void Bind_ShouldContinueRightAndLeaveLeft()
    {
        var calls = 0;

        Either<int, string>.Right("a").Bind(value =>
        {
            calls++;
            return Either<int, string>.Right(value + "!");
        }).Should().Be(Either<int, string>.Right("a!"));

        Either<int, string>.Left(1).Bind<string>(value =>
        {
            calls++;
            return Either<int, string>.Right(value);
        }).Should().Be(Either<int, string>.Left(1));
        calls.Should().Be(1);

        FluentActions.Invoking(() => Either<int, string>.Right("a").Bind<string>(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN two eithers WHEN compared THEN side and payload determine equality and hashing.</summary>
    [Fact]
    public void Equality_ShouldCompareSideAndPayload()
    {
        Either<int, string>.Left(1).Should().Be(Either<int, string>.Left(1));
        Either<int, string>.Left(1).Should().NotBe(Either<int, string>.Left(2));
        Either<int, string>.Left(1).Should().NotBe(Either<int, string>.Right("1"));
        Either<int, string>.Right("a").Should().Be(Either<int, string>.Right("a"));
        Either<int, string>.Right("a").GetHashCode().Should().Be(Either<int, string>.Right("a").GetHashCode());
    }

    /// <summary>GIVEN identical type arguments WHEN either side is used THEN the sides stay distinct.</summary>
    [Fact]
    public void SameTypeArguments_ShouldKeepSidesDistinct()
    {
        var left = Either<int, int>.Left(1);
        var right = Either<int, int>.Right(1);

        left.IsLeft.Should().BeTrue();
        right.IsRight.Should().BeTrue();
        left.Should().NotBe(right);
    }
}
