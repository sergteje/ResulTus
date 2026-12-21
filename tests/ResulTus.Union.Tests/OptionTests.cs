// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Union.Tests;

/// <summary>Contracts of <see cref="Option{T}"/>.</summary>
public class OptionTests
{
    /// <summary>GIVEN no value WHEN read as an option THEN it is None with default fallbacks.</summary>
    [Fact]
    public void Default_ShouldBeNone()
    {
        var option = default(Option<int>);

        option.IsNone.Should().BeTrue();
        option.IsSome.Should().BeFalse();
        option.TryGetValue(out var value).Should().BeFalse();
        value.Should().Be(0);
        option.GetValueOrDefault().Should().Be(0);
        option.GetValueOr(7).Should().Be(7);
        option.Match(static _ => "some", static () => "none").Should().Be("none");
        option.Should().Be(Option<int>.None);
    }

    /// <summary>GIVEN a payload WHEN wrapped WITH Some THEN every read path observes it.</summary>
    [Fact]
    public void Some_ShouldCarryThePayload()
    {
        var option = Option<int>.Some(42);

        option.IsSome.Should().BeTrue();
        option.IsNone.Should().BeFalse();
        option.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(42);
        option.GetValueOrDefault().Should().Be(42);
        option.GetValueOr(7).Should().Be(42);
        option.Match(static v => v * 2, static () => -1).Should().Be(84);
    }

    /// <summary>GIVEN an option WHEN Match receives a null callback THEN it throws.</summary>
    [Fact]
    public void Match_ShouldRejectNullCallbacks()
    {
        var option = Option<int>.Some(1);

        FluentActions.Invoking(() => option.Match<string>(null!, static () => "none"))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => option.Match<string>(static _ => "some", null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN Some THEN Map transforms; GIVEN None THEN the map is skipped.</summary>
    [Fact]
    public void Map_ShouldTransformSomeAndSkipNone()
    {
        var calls = 0;

        var mapped = Option<int>.Some(3).Map(value =>
        {
            calls++;
            return value + 1;
        });

        mapped.Should().Be(Option<int>.Some(4));
        calls.Should().Be(1);

        Option<int>.None.Map<int>(value =>
        {
            calls++;
            return value + 1;
        }).Should().Be(Option<int>.None);
        calls.Should().Be(1);

        FluentActions.Invoking(() => Option<int>.Some(1).Map<int>(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN Some THEN Bind runs the continuation; GIVEN None THEN it is skipped.</summary>
    [Fact]
    public void Bind_ShouldContinueSomeAndSkipNone()
    {
        var calls = 0;

        var bound = Option<int>.Some(3).Bind(value =>
        {
            calls++;
            return value > 0 ? Option<string>.Some(value.ToString()) : Option<string>.None;
        });

        bound.Should().Be(Option<string>.Some("3"));
        calls.Should().Be(1);

        Option<int>.None.Bind<string>(value =>
        {
            calls++;
            return Option<string>.Some(value.ToString());
        }).Should().Be(Option<string>.None);
        calls.Should().Be(1);

        FluentActions.Invoking(() => Option<int>.Some(1).Bind<string>(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN a predicate WHEN Filter rejects or the option is None THEN the result is None.</summary>
    [Fact]
    public void Filter_ShouldKeepOnlyAcceptedSome()
    {
        var calls = 0;

        Option<int>.Some(4).Filter(value =>
        {
            calls++;
            return value % 2 == 0;
        }).Should().Be(Option<int>.Some(4));

        Option<int>.Some(3).Filter(value =>
        {
            calls++;
            return value % 2 == 0;
        }).Should().Be(Option<int>.None);
        calls.Should().Be(2);

        Option<int>.None.Filter(value =>
        {
            calls++;
            return true;
        }).Should().Be(Option<int>.None);
        calls.Should().Be(2);

        FluentActions.Invoking(() => Option<int>.Some(1).Filter(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN two options WHEN compared THEN state and payload determine equality and hashing.</summary>
    [Fact]
    public void Equality_ShouldCompareStateAndPayload()
    {
        Option<int>.Some(1).Should().Be(Option<int>.Some(1));
        Option<int>.Some(1).Should().NotBe(Option<int>.Some(2));
        Option<int>.Some(1).Should().NotBe(Option<int>.None);
        Option<int>.None.Should().Be(default(Option<int>));
        Option<int>.Some(1).GetHashCode().Should().Be(Option<int>.Some(1).GetHashCode());
    }

    /// <summary>GIVEN a reference payload of null WHEN wrapped WITH Some THEN it stays distinct from None.</summary>
    [Fact]
    public void Some_ShouldDistinguishNullFromNone()
    {
        var someNull = Option<string>.Some(null!);

        someNull.IsSome.Should().BeTrue();
        someNull.TryGetValue(out var value).Should().BeTrue();
        value.Should().BeNull();
        someNull.GetValueOrDefault().Should().BeNull();
        someNull.GetValueOr("fallback").Should().BeNull();
        someNull.Should().NotBe(Option<string>.None);
        Option<string>.None.GetValueOr("fallback").Should().Be("fallback");
    }

    /// <summary>GIVEN the option type WHEN inspected THEN it exposes no naked Value property.</summary>
    [Fact]
    public void Option_ShouldNotExposeANakedValueProperty()
        => typeof(Option<int>).GetProperty("Value").Should().BeNull();
}
