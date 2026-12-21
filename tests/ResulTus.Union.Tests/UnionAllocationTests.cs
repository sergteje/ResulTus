// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Union.Tests;

/// <summary>The value-type families do not box their payload on the matching path.</summary>
public class UnionAllocationTests
{
    /// <summary>GIVEN value-type payloads WHEN Match runs THEN no heap memory is allocated.</summary>
    [Fact]
    public void Match_OnValueTypePayloads_ShouldNotAllocate()
    {
        var option = Option<int>.Some(42);
        var either = Either<int, string>.Right("ok");
        var union = Union<int, long>.Second(7L);

        Consume(option, either, union);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var sum = Consume(option, either, union);
        var after = GC.GetAllocatedBytesForCurrentThread();

        sum.Should().Be(51);
        (after - before).Should().Be(0);
    }

    private static int Consume(Option<int> option, Either<int, string> either, Union<int, long> union)
        => option.Match(static value => value, static () => 0)
            + either.Match(static value => value, static text => text.Length)
            + union.Match(static value => value, static value => (int)value);
}
