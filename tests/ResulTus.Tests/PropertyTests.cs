// Copyright (c) ResulTus. All rights reserved.

using CsCheck;
using ResulTus.TestInfrastructure;

namespace ResulTus.Tests;

/// <summary>Generated properties of the core result state and active payload.</summary>
public class PropertyTests
{
    /// <summary>GIVEN bounded values WHEN constructing results THEN only the selected branch observes the payload.</summary>
    [Fact]
    public void Match_PreservesStateAndPayload()
    {
        PropertyChecks.Run(Gen.Int[-1000, 1000], value =>
        {
            var error = Error.Validation($"E{value}");
            foreach (var success in new[] { true, false })
            {
                var result = success ? Result<int>.Success(value) : Result<int>.Failure(error);
                var successCalls = 0;
                var errorCalls = 0;
                result.Match(actual =>
                {
                    successCalls++;
                    Assert.Equal(value, actual);
                    return true;
                }, actual =>
                {
                    errorCalls++;
                    Assert.Equal(error, actual);
                    return false;
                }).Should().Be(success);
                Assert.Equal(success ? 1 : 0, successCalls);
                Assert.Equal(success ? 0 : 1, errorCalls);
                Assert.Equal(success, result.TryGetValue(out _));
                Assert.Equal(!success, result.TryGetError(out _));
            }
        }, static value => value.ToString());
    }

    /// <summary>GIVEN nullable generated payloads WHEN representing either state THEN null does not determine the discriminant.</summary>
    [Fact]
    public void TypedResult_PreservesNullableValuesAndDefaults()
    {
        PropertyChecks.Run(Gen.Int[-1000, 1000], value =>
        {
            string? payload = value % 2 == 0 ? null : value.ToString();
            var success = Result<string?, string?>.Success(payload);
            var failure = Result<string?, string?>.Failure(payload);
            Assert.True(success.TryGetValue(out var actualValue));
            Assert.Equal(payload, actualValue);
            Assert.False(success.TryGetError(out _));
            Assert.True(failure.TryGetError(out var actualError));
            Assert.Equal(payload, actualError);
            Assert.False(failure.TryGetValue(out _));
            Assert.NotEqual(success, failure);
            Assert.Equal(Result<string?, string?>.Failure(null), default);
            Assert.Equal(Result<int>.Failure(Error.None), default);
            Assert.Equal(Result.Failure(Error.None), default);
        }, static value => value.ToString());
    }

    /// <summary>GIVEN a deliberately false generated identity WHEN it fails THEN capture and replay the exact counterexample.</summary>
    [Fact]
    public void Harness_ReplaysAnIntentionallyWrongProperty()
    {
        var failingInput = 0;
        var calls = 0;
        var failure = Assert.Throws<InvalidOperationException>(() => PropertyChecks.Run(
            Gen.Int[1, 100], value =>
            {
                if (++calls != 4)
                    return;
                failingInput = value;
                Assert.Equal(value, value + 1);
            }, static value => value.ToString(), PropertyChecks.DefaultSeed, 4));
        Assert.Contains("iteration 4", failure.Message);
        Assert.Contains($"counterexample: {failingInput}", failure.Message);
        Assert.NotNull(failure.InnerException);

        const string prefix = "replay seed: ";
        var start = failure.Message.IndexOf(prefix, StringComparison.Ordinal) + prefix.Length;
        var end = failure.Message.IndexOf(';', start);
        var replay = failure.Message[start..end];
        Assert.NotEqual(PropertyChecks.DefaultSeed, replay);
        PropertyChecks.Run(Gen.Int[1, 100], value => Assert.Equal(failingInput, value),
            static value => value.ToString(), replay, 1);
    }
}
