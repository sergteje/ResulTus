// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Union.Tests;

/// <summary>Contracts of <see cref="Union{T1, T2}"/>.</summary>
public class UnionTests
{
    /// <summary>GIVEN no value WHEN read as a union THEN it is a default First.</summary>
    [Fact]
    public void Default_ShouldBeFirst()
    {
        var union = default(Union<int, string>);

        union.IsFirst.Should().BeTrue();
        union.IsSecond.Should().BeFalse();
        union.TryGetFirst(out var first).Should().BeTrue();
        first.Should().Be(0);
        union.TryGetSecond(out _).Should().BeFalse();
        union.Match(static v => $"first:{v}", static v => $"second:{v}").Should().Be("first:0");
        union.Should().Be(Union<int, string>.First(0));
    }

    /// <summary>GIVEN each factory WHEN read THEN the active alternative and value are observed.</summary>
    [Fact]
    public void Alternatives_ShouldCarryTheirValue()
    {
        var first = Union<int, string>.First(7);
        var second = Union<int, string>.Second("ok");

        first.IsFirst.Should().BeTrue();
        first.IsSecond.Should().BeFalse();
        first.TryGetFirst(out var firstValue).Should().BeTrue();
        firstValue.Should().Be(7);
        first.TryGetSecond(out _).Should().BeFalse();
        first.Match(static v => $"first:{v}", static v => $"second:{v}").Should().Be("first:7");

        second.IsFirst.Should().BeFalse();
        second.IsSecond.Should().BeTrue();
        second.TryGetFirst(out _).Should().BeFalse();
        second.TryGetSecond(out var secondValue).Should().BeTrue();
        secondValue.Should().Be("ok");
        second.Match(static v => $"first:{v}", static v => $"second:{v}").Should().Be("second:ok");
    }

    /// <summary>GIVEN a union WHEN Match receives a null callback THEN it throws.</summary>
    [Fact]
    public void Match_ShouldRejectNullCallbacks()
    {
        var union = Union<int, string>.First(1);

        FluentActions.Invoking(() => union.Match<string>(null!, static _ => "second"))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => union.Match<string>(static _ => "first", null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN each alternative WHEN MapFirst runs THEN only the first transforms.</summary>
    [Fact]
    public void MapFirst_ShouldTransformOnlyFirst()
    {
        var calls = 0;

        Union<int, string>.First(1).MapFirst(value =>
        {
            calls++;
            return value + 1;
        }).Should().Be(Union<int, string>.First(2));

        Union<int, string>.Second("a").MapFirst(value =>
        {
            calls++;
            return value + 1;
        }).Should().Be(Union<int, string>.Second("a"));
        calls.Should().Be(1);

        FluentActions.Invoking(() => Union<int, string>.First(1).MapFirst<string>(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN each alternative WHEN MapSecond runs THEN only the second transforms.</summary>
    [Fact]
    public void MapSecond_ShouldTransformOnlySecond()
    {
        var calls = 0;

        Union<int, string>.Second("a").MapSecond(value =>
        {
            calls++;
            return value + "!";
        }).Should().Be(Union<int, string>.Second("a!"));

        Union<int, string>.First(1).MapSecond<string>(value =>
        {
            calls++;
            return value + "!";
        }).Should().Be(Union<int, string>.First(1));
        calls.Should().Be(1);

        FluentActions.Invoking(() => Union<int, string>.Second("a").MapSecond<int>(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN two unions WHEN compared THEN alternative and payload determine equality and hashing.</summary>
    [Fact]
    public void Equality_ShouldCompareAlternativeAndPayload()
    {
        Union<int, string>.First(1).Should().Be(Union<int, string>.First(1));
        Union<int, string>.First(1).Should().NotBe(Union<int, string>.First(2));
        Union<int, string>.First(1).Should().NotBe(Union<int, string>.Second("1"));
        Union<int, string>.Second("a").Should().Be(Union<int, string>.Second("a"));
        Union<int, string>.Second("a").GetHashCode().Should().Be(Union<int, string>.Second("a").GetHashCode());
    }
}
