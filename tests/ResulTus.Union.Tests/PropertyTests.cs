// Copyright (c) ResulTus. All rights reserved.

using CsCheck;
using ResulTus.TestInfrastructure;

namespace ResulTus.Union.Tests;

/// <summary>Generated discriminant and payload properties of options, either values and unions.</summary>
public class PropertyTests
{
    /// <summary>GIVEN nullable payloads and option states WHEN matching and mapping THEN exactly one callback runs.</summary>
    [Fact]
    public void Option_PreservesActiveCase()
    {
        PropertyChecks.Run(Gen.Int[-1000, 1000], value =>
        {
            string? payload = value % 2 == 0 ? null : value.ToString();
            foreach (var hasValue in new[] { true, false })
            {
                var option = hasValue ? Option<string?>.Some(payload) : default;
                var some = 0;
                var none = 0;
                var selected = option.Match(actual =>
                {
                    some++;
                    Assert.Equal(payload, actual);
                    return true;
                }, () => { none++; return false; });
                Assert.Equal(hasValue, selected);
                Assert.Equal(hasValue ? 1 : 0, some);
                Assert.Equal(hasValue ? 0 : 1, none);
                Assert.Equal(option, option.Map(static x => x));
            }
        }, static value => value.ToString());
    }

    /// <summary>GIVEN same-type alternatives WHEN mapping THEN the selected discriminant and functor laws remain intact.</summary>
    [Fact]
    public void EitherAndUnion_PreserveActiveCase()
    {
        PropertyChecks.Run(Gen.Int[-1000, 1000], value =>
        {
            foreach (var second in new[] { true, false })
            {
                var either = second ? Either<int, int>.Right(value) : Either<int, int>.Left(value);
                var union = second ? Union<int, int>.Second(value) : Union<int, int>.First(value);
                var firstCalls = 0;
                var secondCalls = 0;
                int First(int x) { firstCalls++; return x + 1; }
                int Second(int x) { secondCalls++; return x + 2; }
                Assert.Equal(second ? Either<int, int>.Right(value + 2) : Either<int, int>.Left(value + 1), either.BiMap(First, Second));
                Assert.Equal(second ? Union<int, int>.Second(value + 2) : Union<int, int>.First(value + 1), union.BiMap(First, Second));
                Assert.Equal(second ? 0 : 2, firstCalls);
                Assert.Equal(second ? 2 : 0, secondCalls);
                Assert.Equal(either, either.BiMap(static x => x, static x => x));
                Assert.Equal(union, union.BiMap(static x => x, static x => x));
                Assert.Equal(either.BiMap(static x => (x + 1) * 3, static x => (x + 2) * 4),
                    either.BiMap(static x => x + 1, static x => x + 2).BiMap(static x => x * 3, static x => x * 4));
                Assert.Equal(union.BiMap(static x => (x + 1) * 3, static x => (x + 2) * 4),
                    union.BiMap(static x => x + 1, static x => x + 2).BiMap(static x => x * 3, static x => x * 4));
            }
        }, static value => value.ToString());
    }

    /// <summary>GIVEN both value alternatives WHEN reading and matching THEN only the active alternative is observed.</summary>
    [Fact]
    public void Union_AccessorsAndMatch_PreserveActiveCase()
    {
        var first = Union<int, int>.First(7);
        var second = Union<int, int>.Second(11);

        Assert.True(first.IsFirst);
        Assert.False(first.IsSecond);
        Assert.True(first.TryGetFirst(out var firstValue));
        Assert.Equal(7, firstValue);
        Assert.False(first.TryGetSecond(out _));

        Assert.False(second.IsFirst);
        Assert.True(second.IsSecond);
        Assert.False(second.TryGetFirst(out _));
        Assert.True(second.TryGetSecond(out var secondValue));
        Assert.Equal(11, secondValue);

        Assert.Equal(8, first.Match(static value => value + 1, static value => value + 2));
        Assert.Equal(13, second.Match(static value => value + 1, static value => value + 2));
    }

    /// <summary>GIVEN both value alternatives WHEN mapping THEN the selected side transforms and the other stays intact.</summary>
    [Fact]
    public void Union_MapFirstAndSecond_PreserveOtherAlternative()
    {
        var first = Union<int, int>.First(7);
        var second = Union<int, int>.Second(11);

        Assert.Equal(Union<int, int>.First(8), first.MapFirst(static value => value + 1));
        Assert.Equal(second, second.MapFirst(static value => value + 1));

        Assert.Equal(first, first.MapSecond(static value => value + 2));
        Assert.Equal(Union<int, int>.Second(13), second.MapSecond(static value => value + 2));
    }

    /// <summary>GIVEN both either alternatives WHEN reading and matching THEN only the active alternative is observed.</summary>
    [Fact]
    public void Either_AccessorsAndMatch_PreserveActiveCase()
    {
        var left = Either<int, int>.Left(7);
        var right = Either<int, int>.Right(11);

        Assert.True(left.IsLeft);
        Assert.False(left.IsRight);
        Assert.True(left.TryGetLeft(out var leftValue));
        Assert.Equal(7, leftValue);
        Assert.False(left.TryGetRight(out _));

        Assert.False(right.IsLeft);
        Assert.True(right.IsRight);
        Assert.False(right.TryGetLeft(out _));
        Assert.True(right.TryGetRight(out var rightValue));
        Assert.Equal(11, rightValue);

        Assert.Equal(8, left.Match(static value => value + 1, static value => value + 2));
        Assert.Equal(13, right.Match(static value => value + 1, static value => value + 2));
    }

    /// <summary>GIVEN both either alternatives WHEN mapping and binding THEN the selected side transforms and the other stays intact.</summary>
    [Fact]
    public void Either_MapAndBind_PreserveOtherAlternative()
    {
        var left = Either<int, int>.Left(7);
        var right = Either<int, int>.Right(11);

        Assert.Equal(left, left.Map(static value => value + 2));
        Assert.Equal(Either<int, int>.Right(13), right.Map(static value => value + 2));

        Assert.Equal(Either<int, int>.Left(8), left.MapLeft(static value => value + 1));
        Assert.Equal(right, right.MapLeft(static value => value + 1));

        Assert.Equal(left, left.Bind(static value => Either<int, int>.Right(value + 2)));
        Assert.Equal(Either<int, int>.Right(13), right.Bind(static value => Either<int, int>.Right(value + 2)));
    }

    /// <summary>GIVEN both option states WHEN reading and selecting a fallback THEN only the present value is observed.</summary>
    [Fact]
    public void Option_AccessorsAndFallbacks_PreserveActiveCase()
    {
        var some = Option<int>.Some(7);
        var none = Option<int>.None;

        Assert.True(some.IsSome);
        Assert.False(some.IsNone);
        Assert.True(some.TryGetValue(out var value));
        Assert.Equal(7, value);
        Assert.False(none.IsSome);
        Assert.True(none.IsNone);
        Assert.False(none.TryGetValue(out _));

        Assert.Equal(7, some.GetValueOrDefault());
        Assert.Equal(0, none.GetValueOrDefault());
        Assert.Equal(7, some.GetValueOr(13));
        Assert.Equal(13, none.GetValueOr(13));
    }

    /// <summary>GIVEN both option states WHEN binding, filtering and selecting alternatives THEN only the appropriate value is returned.</summary>
    [Fact]
    public void Option_BindFilterAndAlternatives_PreserveActiveCase()
    {
        var some = Option<int>.Some(7);
        var none = Option<int>.None;

        Assert.Equal(Option<int>.Some(8), some.Bind(static value => Option<int>.Some(value + 1)));
        Assert.Equal(none, none.Bind(static value => Option<int>.Some(value + 1)));
        Assert.Equal(some, some.Filter(static value => value > 0));
        Assert.Equal(none, none.Filter(static value => value > 0));
        Assert.Equal(none, some.Filter(static value => value < 0));

        Assert.Equal(7, some.GetValueOrElse(static () => 13));
        Assert.Equal(13, none.GetValueOrElse(static () => 13));
        Assert.Equal(some, some.OrElse(static () => Option<int>.Some(13)));
        Assert.Equal(Option<int>.Some(13), none.OrElse(static () => Option<int>.Some(13)));
    }
}
