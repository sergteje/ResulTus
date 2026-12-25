// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;

namespace ResulTus.Serialization.Tests;

/// <summary>Strict envelope validation across unit, generic and typed result converters.</summary>
public class StrictEnvelopeTests
{
    /// <summary>GIVEN an invalid unit envelope, WHEN strict, THEN deserialization fails.</summary>
    [Theory]
    [InlineData("""{"isSuccess":true,"isSuccess":true}""")]
    [InlineData("""{"isSuccess":false,"error":{"code":"x","type":"Failure"},"error":{"code":"y","type":"Failure"}}""")]
    [InlineData("""{"isSuccess":true,"error":{"code":"x","type":"Failure"}}""")]
    [InlineData("""{"isSuccess":true,"value":null}""")]
    [InlineData("""{"isSuccess":true,"isFailure":false}""")]
    [InlineData("""{"isSuccess":false}""")]
    [InlineData("""{"error":{"code":"x","type":"Failure"}}""")]
    [InlineData("""{"isSuccess":"true"}""")]
    public void StrictUnit_ShouldRejectInvalidEnvelope(string json)
    {
        foreach (var options in StrictOptions())
        {
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Result>(json, options));
        }
    }

    /// <summary>GIVEN an invalid value envelope, WHEN strict, THEN deserialization fails.</summary>
    [Theory]
    [InlineData("""{"isSuccess":true,"isSuccess":false,"value":1}""")]
    [InlineData("""{"isSuccess":true,"value":1,"value":2}""")]
    [InlineData("""{"isSuccess":false,"error":{"code":"x","type":"Failure"},"error":{"code":"y","type":"Failure"}}""")]
    [InlineData("""{"value":1,"error":{"code":"x","type":"Failure"},"isSuccess":true}""")]
    [InlineData("""{"isSuccess":false,"value":1,"error":{"code":"x","type":"Failure"}}""")]
    [InlineData("""{"isSuccess":true,"value":1,"unknown":{"value":2}}""")]
    [InlineData("""{"isSuccess":true}""")]
    [InlineData("""{"isSuccess":false}""")]
    [InlineData("""{"value":1}""")]
    public void StrictGeneric_ShouldRejectInvalidEnvelope(string json)
    {
        foreach (var options in StrictOptions())
        {
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Result<int>>(json, options));
        }
    }

    /// <summary>GIVEN an invalid typed envelope, WHEN strict, THEN deserialization fails.</summary>
    [Theory]
    [InlineData("""{"isSuccess":true,"isSuccess":false,"value":1}""")]
    [InlineData("""{"isSuccess":true,"value":1,"value":2}""")]
    [InlineData("""{"isSuccess":false,"error":"x","error":"y"}""")]
    [InlineData("""{"error":"x","value":1,"isSuccess":true}""")]
    [InlineData("""{"isSuccess":false,"value":1,"error":"x"}""")]
    [InlineData("""{"isSuccess":true,"value":1,"unknown":null}""")]
    [InlineData("""{"isSuccess":true}""")]
    [InlineData("""{"isSuccess":false}""")]
    [InlineData("""{"value":1}""")]
    public void StrictTyped_ShouldRejectInvalidEnvelope(string json)
    {
        foreach (var options in StrictOptions())
        {
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Result<int, string>>(json, options));
        }
    }

    /// <summary>GIVEN valid strict envelopes, WHEN read, THEN order and nullable payload behavior remain.</summary>
    [Fact]
    public void StrictReaders_ShouldAcceptValidEnvelopes()
    {
        foreach (var options in StrictOptions())
        {
            JsonSerializer.Deserialize<Result>("""{"isSuccess":true}""", options).IsSuccess.Should().BeTrue();
            JsonSerializer.Deserialize<Result>("""{"error":{"code":"x","type":"Failure"},"isSuccess":false}""", options)
                .IsFailure.Should().BeTrue();
            JsonSerializer.Deserialize<Result<int>>("""{"value":42,"isSuccess":true}""", options)
                .GetValueOrDefault().Should().Be(42);
            JsonSerializer.Deserialize<Result<string>>("""{"isSuccess":true,"value":null}""", options)
                .IsSuccess.Should().BeTrue();
            JsonSerializer.Deserialize<Result<int>>("""{"error":{"code":"x","type":"Failure"},"isSuccess":false}""", options)
                .IsFailure.Should().BeTrue();

            var typed = JsonSerializer.Deserialize<Result<int, string>>("""{"error":"bad","isSuccess":false}""", options);
            typed.Deconstruct(out var success, out _, out var error);
            success.Should().BeFalse();
            error.Should().Be("bad");
            JsonSerializer.Deserialize<Result<int, string>>("""{"value":42,"isSuccess":true}""", options)
                .IsSuccess.Should().BeTrue();

            JsonSerializer.Serialize(Result<int>.Success(42), options)
                .Should().Be("""{"isSuccess":true,"value":42}""");
        }
    }

    /// <summary>GIVEN the old registration, WHEN reading duplicate or unknown fields, THEN the previous contract remains.</summary>
    [Fact]
    public void DefaultReaders_ShouldKeepPermissiveBehavior()
    {
        var options = new JsonSerializerOptions().AddResulTusConverters();
        JsonSerializer.Deserialize<Result>("""{"isSuccess":false,"isSuccess":true,"unknown":1}""", options)
            .IsSuccess.Should().BeTrue();
        JsonSerializer.Deserialize<Result<int>>("""{"isSuccess":true,"value":1,"value":2,"error":{"code":"x","type":"Failure"}}""", options)
            .GetValueOrDefault().Should().Be(2);
        JsonSerializer.Deserialize<Result<int, string>>("""{"isSuccess":true,"value":1,"error":"ignored","unknown":1}""", options)
            .IsSuccess.Should().BeTrue();
    }

    private static IEnumerable<JsonSerializerOptions> StrictOptions()
    {
        yield return new JsonSerializerOptions().AddResulTusConverters(strictValidation: true);

        var context = ResultConverterTestContext.Default;
        var direct = new JsonSerializerOptions();
        direct.Converters.Add(new UnitResultJsonConverter(strictValidation: true));
        direct.Converters.Add(new ResultJsonConverter<int>(context.Int32, strictValidation: true));
        direct.Converters.Add(new ResultJsonConverter<string>(context.String, strictValidation: true));
        direct.Converters.Add(new ResultJsonConverter<int, string>(context.Int32, context.String, strictValidation: true));
        yield return direct;
    }
}
