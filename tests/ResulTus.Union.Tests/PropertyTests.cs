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
}
