// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace ResulTus.Serialization.Tests;

/// <summary>Exercises opt-in Error member validation independently of Result envelopes.</summary>
public sealed class StrictErrorTests
{
    private static readonly JsonSerializerOptions Compatible = new JsonSerializerOptions().AddResulTusConverters();
    private static readonly JsonSerializerOptions Strict = new JsonSerializerOptions()
        .AddResulTusConverters(strictValidation: false, ErrorJsonReadOptions.RejectDuplicateMembers);

    /// <summary>Recognized duplicates are rejected only when explicitly selected, including escaped names and nulls.</summary>
    /// <param name="json">An Error containing duplicate recognized members.</param>
    /// <param name="code">The last compatible code.</param>
    /// <param name="message">The last compatible message.</param>
    /// <param name="type">The last compatible type.</param>
    [Theory]
    [InlineData("""{"code":"first","code":"last","type":"Failure"}""", "last", null, ErrorType.Failure)]
    [InlineData("""{"code":null,"c\u006fde":"last","type":"Failure"}""", "last", null, ErrorType.Failure)]
    [InlineData("""{"code":"last","message":"old","message":null,"type":"Failure"}""", "last", null, ErrorType.Failure)]
    [InlineData("""{"code":"last","message":null,"message":"new","type":"Failure"}""", "last", "new", ErrorType.Failure)]
    [InlineData("""{"code":"last","type":"Failure","type":"Validation"}""", "last", null, ErrorType.Validation)]
    public void GivenDuplicateMembers_WhenStrictReading_ThenCompatibleReadingRemainsLastValid(
        string json, string code, string? message, ErrorType type)
    {
        var compatible = JsonSerializer.Deserialize<Error>(json, Compatible);
        compatible.Code.Should().Be(code);
        compatible.Message.Should().Be(message);
        compatible.Type.Should().Be(type);
        var strict = () => JsonSerializer.Deserialize<Error>(json, Strict);
        strict.Should().Throw<JsonException>().WithMessage("*Duplicate Error property*");
    }

    /// <summary>Unknown members retain independent handling and are not traversed recursively.</summary>
    [Fact]
    public void GivenUnknownAndNestedMembers_WhenUnknownPolicyChanges_ThenOnlySelectedPolicyRejects()
    {
        const string json = """{"code":"x","extra":{"code":"a","code":"b"},"extra":null,"Code":"other","type":"Failure"}""";
        JsonSerializer.Deserialize<Error>(json, Strict).Should().Be(Error.Failure("x"));

        var unknownOnly = new JsonSerializerOptions();
        unknownOnly.Converters.Add(new ErrorJsonConverter(ErrorJsonReadOptions.RejectUnknownMembers));
        var unknown = () => JsonSerializer.Deserialize<Error>(json, unknownOnly);
        unknown.Should().Throw<JsonException>().WithMessage("*Unknown Error property*");

        const string duplicatesOnly = """{"code":"first","code":"last","type":"Failure"}""";
        JsonSerializer.Deserialize<Error>(duplicatesOnly, unknownOnly).Should().Be(Error.Failure("last"));

        var both = new JsonSerializerOptions().AddResulTusConverters(false,
            ErrorJsonReadOptions.RejectDuplicateMembers | ErrorJsonReadOptions.RejectUnknownMembers);
        var duplicate = () => JsonSerializer.Deserialize<Error>(duplicatesOnly, both);
        duplicate.Should().Throw<JsonException>().WithMessage("*Duplicate Error property*");
    }

    /// <summary>Malformed recognized members and invalid None shapes are rejected by the strict reader.</summary>
    /// <param name="json">The malformed Error JSON.</param>
    [Theory]
    [InlineData("""{"code":1,"type":"Failure"}""")]
    [InlineData("""{"code":"x","message":{},"type":"Failure"}""")]
    [InlineData("""{"code":null,"type":"Failure"}""")]
    [InlineData("""{"code":"x","type":"None"}""")]
    [InlineData("""{"code":"","message":"not null","type":"None"}""")]
    [InlineData("""{"code":"x","type":"unrecognized sensitive value"}""")]
    [InlineData("""{"code":"x","type":null}""")]
    [InlineData("""{"code":"x"}""")]
    public void GivenMalformedError_WhenStrictReading_ThenJsonExceptionDoesNotExposePayload(string json)
    {
        var read = () => JsonSerializer.Deserialize<Error>(json, Strict);
        read.Should().Throw<JsonException>().Which.Message.Should().NotContain("unrecognized sensitive value");
    }

    /// <summary>All Error serialization bytes, including None and nullable message, remain unchanged.</summary>
    [Fact]
    public void GivenStrictReader_WhenWriting_ThenWireFormatIsUnchanged()
    {
        JsonSerializer.Serialize(Error.None, Strict).Should().Be("""{"code":"","type":"None"}""");
        JsonSerializer.Serialize(Error.Failure("x"), Strict).Should().Be("""{"code":"x","type":"Failure"}""");
        JsonSerializer.Serialize(Error.Validation("x", "bad"), Strict)
            .Should().Be("""{"code":"x","message":"bad","type":"Validation"}""");
        JsonSerializer.Deserialize<Error>("""{"type":"n\u006fne","message":null,"code":""}""", Strict)
            .Should().Be(Error.None);
    }

    /// <summary>The strict option applies to native embedded Error members, not only top-level Error.</summary>
    [Fact]
    public void GivenEmbeddedError_WhenRegistrationIsStrict_ThenUnitGenericAndTypedResultRejectDuplicates()
    {
        const string json = """{"isSuccess":false,"error":{"code":"a","code":"b","type":"Failure"}}""";
        JsonSerializer.Deserialize<Result>(json, Compatible).TryGetError(out var compatible).Should().BeTrue();
        compatible.Should().Be(Error.Failure("b"));
        var unit = () => JsonSerializer.Deserialize<Result>(json, Strict);
        var generic = () => JsonSerializer.Deserialize<Result<int>>(json, Strict);
        var typed = () => JsonSerializer.Deserialize<Result<int, Error>>(json, Strict);
        unit.Should().Throw<JsonException>().WithMessage("*Duplicate Error property*");
        generic.Should().Throw<JsonException>().WithMessage("*Duplicate Error property*");
        typed.Should().Throw<JsonException>().WithMessage("*Duplicate Error property*");

        var strictEnvelopeOnly = new JsonSerializerOptions().AddResulTusConverters(strictValidation: true);
        JsonSerializer.Deserialize<Result>(json, strictEnvelopeOnly).TryGetError(out var embedded).Should().BeTrue();
        embedded.Should().Be(Error.Failure("b"));
        JsonSerializer.Serialize(Result<int>.Failure(Error.Failure("x")), Strict)
            .Should().Be("""{"isSuccess":false,"error":{"code":"x","type":"Failure"}}""");
    }

    /// <summary>Explicit metadata-bound converters use the same strict policy without reflection-based factories.</summary>
    [Fact]
    public void GivenGeneratedMetadata_WhenStrictReading_ThenErrorAndResultRespectMemberPolicy()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new ErrorJsonConverter(ErrorJsonReadOptions.RejectDuplicateMembers));
        options.Converters.Add(new ResultJsonConverter<int>(
            ResultConverterTestContext.Default.Int32, strictValidation: true, ErrorJsonReadOptions.RejectDuplicateMembers));
        var context = new StrictErrorTestContext(options);

        var error = () => JsonSerializer.Deserialize(
            """{"code":"a","code":"b","type":"Failure"}""", context.Error);
        var result = () => JsonSerializer.Deserialize(
            """{"error":{"code":"a","code":"b","type":"Failure"},"isSuccess":false}""", context.StrictResult);
        error.Should().Throw<JsonException>().WithMessage("*Duplicate Error property*");
        result.Should().Throw<JsonException>().WithMessage("*Duplicate Error property*");
        JsonSerializer.Deserialize("""{"isSuccess":true,"value":7}""", context.StrictResult)
            .GetValueOrDefault().Should().Be(7);
    }

    /// <summary>Undefined policy bits are rejected before converters are used or registered.</summary>
    [Fact]
    public void GivenUndefinedFlags_WhenConstructingOrRegistering_ThenThrowsWithoutRegisteringConverters()
    {
        var invalid = (ErrorJsonReadOptions)8;
        var options = new JsonSerializerOptions();
        var converter = () => new ErrorJsonConverter(invalid);
        var registration = () => options.AddResulTusConverters(false, invalid);
        converter.Should().Throw<ArgumentOutOfRangeException>();
        registration.Should().Throw<ArgumentOutOfRangeException>();
        options.Converters.Should().BeEmpty();
    }
}

[JsonSerializable(typeof(Error))]
[JsonSerializable(typeof(Result<int>), TypeInfoPropertyName = "StrictResult")]
internal partial class StrictErrorTestContext : JsonSerializerContext
{
}
