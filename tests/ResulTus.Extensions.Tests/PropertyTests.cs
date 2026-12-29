// Copyright (c) ResulTus. All rights reserved.

using CsCheck;
using ResulTus.TestInfrastructure;

namespace ResulTus.Extensions.Tests;

/// <summary>Generated algebraic laws for value and typed result operators.</summary>
public class PropertyTests
{
    /// <summary>GIVEN bounded values and failures WHEN mapping and binding THEN functor and monad laws hold.</summary>
    [Fact]
    public void MapAndBind_RespectAlgebraicLaws()
    {
        PropertyChecks.Run(Gen.Int[-1000, 1000], value =>
        {
            var error = Error.Validation($"E{value}");
            Result<int> First(int x) => x % 2 == 0 ? Result<int>.Failure(error) : Result<int>.Success(x + 2);
            Result<int> Second(int x) => x % 3 == 0 ? Result<int>.Failure(error) : Result<int>.Success(x * 3);
            Assert.Equal(First(value), Result<int>.Success(value).Bind(First));
            foreach (var result in new[] { Result<int>.Success(value), Result<int>.Failure(error), default })
            {
                Assert.Equal(result, result.Map(static x => x));
                Assert.Equal(result.Map(static x => (x + 2) * 3), result.Map(static x => x + 2).Map(static x => x * 3));
                Assert.Equal(result, result.Bind(Result<int>.Success));
                Assert.Equal(result.Bind(x => First(x).Bind(Second)), result.Bind(First).Bind(Second));
            }
        }, static value => value.ToString());
    }

    /// <summary>GIVEN typed failures including null WHEN composing THEN the original failure is preserved without running callbacks.</summary>
    [Fact]
    public void TypedMapAndBind_PreserveNullableFailures()
    {
        PropertyChecks.Run(Gen.Int[-1000, 1000], value =>
        {
            string? error = value % 2 == 0 ? null : value.ToString();
            Result<int, string?> First(int x) => x % 2 == 0
                ? Result<int, string?>.Failure(error) : Result<int, string?>.Success(x + 2);
            Result<int, string?> Second(int x) => x % 3 == 0
                ? Result<int, string?>.Failure(error) : Result<int, string?>.Success(x * 3);
            Assert.Equal(First(value), Result<int, string?>.Success(value).Bind(First));
            foreach (var result in new[] { Result<int, string?>.Success(value), Result<int, string?>.Failure(error), default })
            {
                Assert.Equal(result, result.Map(static x => x));
                Assert.Equal(result.Map(static x => (x + 2) * 3), result.Map(static x => x + 2).Map(static x => x * 3));
                Assert.Equal(result, result.Bind(Result<int, string?>.Success));
                Assert.Equal(result.Bind(x => First(x).Bind(Second)), result.Bind(First).Bind(Second));
                var calls = 0;
                var mapped = result.Map(x => { calls++; return x; });
                var bound = result.Bind(x => { calls++; return Result<int, string?>.Success(x); });
                Assert.Equal(result.IsSuccess ? 2 : 0, calls);
                Assert.Equal(result, mapped);
                Assert.Equal(result, bound);
            }
        }, static value => value.ToString());
    }
}
