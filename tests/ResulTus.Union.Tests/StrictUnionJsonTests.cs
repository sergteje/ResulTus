// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using ResulTus.Serialization;
using ResulTus.Union.Serialization;

namespace ResulTus.Union.Tests;

/// <summary>Strict Union envelope policies are opt-in and independent of payload serialization.</summary>
public class StrictUnionJsonTests
{
    private static readonly JsonSerializerOptions Strict = new JsonSerializerOptions()
        .AddResulTusUnionConverters(UnionJsonReadOptions.Strict);

    /// <summary>Recognized duplicates are rejected even when identical or escaped.</summary>
    [Theory]
    [InlineData("""{"isSome":true,"isSome":true,"value":1}""")]
    [InlineData("""{"isSome":true,"value":1,"value":2}""")]
    [InlineData("""{"isSome":true,"value":1,"v\u0061lue":2}""")]
    [InlineData("""{"isSome":false,"isSome":false}""")]
    public void StrictOption_ShouldRejectDuplicateMembers(string json)
        => Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Option<int>>(json, Strict));

    /// <summary>Strict Either recognizes duplicate discriminants and either branch payload.</summary>
    [Theory]
    [InlineData("""{"isLeft":true,"isLeft":true,"left":1}""")]
    [InlineData("""{"isLeft":true,"left":1,"left":2}""")]
    [InlineData("""{"isLeft":false,"right":"a","right":"b"}""")]
    [InlineData("""{"isLeft":true,"left":1,"right":"x"}""")]
    [InlineData("""{"isLeft":false,"left":1}""")]
    [InlineData("""{"left":1}""")]
    public void StrictEither_ShouldRejectMalformedMembers(string json)
        => Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Either<int, string>>(json, Strict));

    /// <summary>Strict Union recognizes duplicate discriminants and either branch payload.</summary>
    [Theory]
    [InlineData("""{"isFirst":false,"isFirst":false,"second":"a"}""")]
    [InlineData("""{"isFirst":true,"first":1,"first":2}""")]
    [InlineData("""{"isFirst":false,"second":"a","second":"b"}""")]
    [InlineData("""{"first":1,"isFirst":true,"second":"x"}""")]
    [InlineData("""{"isFirst":false,"first":1}""")]
    [InlineData("""{"isFirst":null,"first":1}""")]
    public void StrictUnion_ShouldRejectMalformedMembers(string json)
        => Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Union<int, string>>(json, Strict));

    /// <summary>A supplied value is contradictory for None, including explicit null and reversed order.</summary>
    [Theory]
    [InlineData("""{"isSome":false,"value":null}""")]
    [InlineData("""{"value":"ignored","isSome":false}""")]
    public void StrictNone_ShouldRejectContradictoryValue(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Option<string>>(json, Strict));
        var compatible = new JsonSerializerOptions().AddResulTusUnionConverters();
        Assert.Equal(Option<string>.None, JsonSerializer.Deserialize<Option<string>>(json, compatible));
    }

    /// <summary>Unknown members can be rejected without enabling duplicate or contradiction validation.</summary>
    [Fact]
    public void UnknownMembers_ShouldBeIndependent()
    {
        const string extraOption = """{"isSome":true,"value":1,"extra":{"x":2}}""";
        const string extraEither = """{"isLeft":true,"left":1,"extra":null}""";
        const string extraUnion = """{"isFirst":true,"first":1,"extra":4}""";
        Assert.Equal(Option<int>.Some(1), JsonSerializer.Deserialize<Option<int>>(extraOption, Strict));
        Assert.Equal(Either<int, string>.Left(1), JsonSerializer.Deserialize<Either<int, string>>(extraEither, Strict));
        Assert.Equal(Union<int, string>.First(1), JsonSerializer.Deserialize<Union<int, string>>(extraUnion, Strict));

        var unknown = new JsonSerializerOptions().AddResulTusUnionConverters(UnionJsonReadOptions.RejectUnknownMembers);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Option<int>>(extraOption, unknown));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Either<int, string>>(extraEither, unknown));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Union<int, string>>(extraUnion, unknown));
        Assert.Equal(Option<int>.Some(2), JsonSerializer.Deserialize<Option<int>>(
            """{"isSome":true,"value":1,"value":2}""", unknown));
        Assert.Equal(Option<int>.None, JsonSerializer.Deserialize<Option<int>>(
            """{"isSome":false,"value":2}""", unknown));
    }

    /// <summary>Compatible duplicates retain the last valid recognized value, including discriminants.</summary>
    [Fact]
    public void Legacy_ShouldKeepLastValidValues()
    {
        var compatible = new JsonSerializerOptions().AddResulTusUnionConverters();
        Assert.Equal(Option<int>.Some(2), JsonSerializer.Deserialize<Option<int>>(
            """{"isSome":false,"isSome":true,"value":1,"value":2}""", compatible));
        Assert.Equal(Either<int, string>.Left(2), JsonSerializer.Deserialize<Either<int, string>>(
            """{"isLeft":false,"left":1,"isLeft":true,"left":2}""", compatible));
        Assert.Equal(Union<int, string>.Second("last"), JsonSerializer.Deserialize<Union<int, string>>(
            """{"isFirst":true,"second":"first","isFirst":false,"second":"last"}""", compatible));
    }

    /// <summary>Strict writing keeps the existing golden wire, nullable payloads and ordering semantics.</summary>
    [Fact]
    public void Strict_ShouldPreserveWireAndNullSemantics()
    {
        Assert.Equal("""{"isSome":true,"value":null}""", JsonSerializer.Serialize(Option<string>.Some(null!), Strict));
        Assert.Equal("""{"isSome":false}""", JsonSerializer.Serialize(Option<string>.None, Strict));
        Assert.Equal("""{"isLeft":false,"right":"ok"}""", JsonSerializer.Serialize(Either<int, string>.Right("ok"), Strict));
        Assert.Equal("""{"isFirst":true,"first":3}""", JsonSerializer.Serialize(Union<int, string>.First(3), Strict));

        Assert.Equal(Option<string>.Some(null!), JsonSerializer.Deserialize<Option<string>>(
            """{"v\u0061lue":null,"isSome":true}""", Strict));
        Assert.Equal(Option<string>.None, JsonSerializer.Deserialize<Option<string>>("""{"isSome":false}""", Strict));
        Assert.Equal(Either<int, string>.Right(null!), JsonSerializer.Deserialize<Either<int, string>>(
            """{"right":null,"isLeft":false}""", Strict));
        Assert.Equal(Union<int, string>.Second(null!), JsonSerializer.Deserialize<Union<int, string>>(
            """{"second":null,"isFirst":false}""", Strict));
    }

    /// <summary>A recognized duplicate is refused before its payload converter is executed again.</summary>
    [Fact]
    public void StrictDuplicate_ShouldNotInvokePayloadTwice()
    {
        var payload = new CountingIntConverter();
        var options = new JsonSerializerOptions();
        options.Converters.Add(payload);
        options.AddResulTusUnionConverters(UnionJsonReadOptions.Strict);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Option<int>>(
            """{"isSome":true,"value":1,"value":2}""", options));
        Assert.Equal(1, payload.ReadCount);
    }

    /// <summary>Strictness is at the envelope only; a payload's JSON converter keeps its own rules.</summary>
    [Fact]
    public void Strict_ShouldNotValidateNestedPayloadMembers()
    {
        var options = new JsonSerializerOptions().AddResulTusUnionConverters(
            UnionJsonReadOptions.Strict | UnionJsonReadOptions.RejectUnknownMembers);
        var option = JsonSerializer.Deserialize<Option<JsonElement>>(
            """{"isSome":true,"value":{"unknown":1,"unknown":2}}""", options);
        Assert.True(option.TryGetValue(out var value));
        Assert.Equal(2, value.GetProperty("unknown").GetInt32());
    }

    /// <summary>All closed metadata constructors support the same strict policies.</summary>
    [Fact]
    public void MetadataConstructors_ShouldUseStrictPolicy()
    {
        var context = UnionTestJsonContext.Default;
        var options = new JsonSerializerOptions();
        options.Converters.Add(new OptionJsonConverter<int>(context.Int32, UnionJsonReadOptions.Strict));
        options.Converters.Add(new EitherJsonConverter<int, string>(context.Int32, context.String, UnionJsonReadOptions.Strict));
        options.Converters.Add(new UnionJsonConverter<int, string>(context.Int32, context.String, UnionJsonReadOptions.Strict));
        Assert.Equal(Option<int>.Some(1), JsonSerializer.Deserialize<Option<int>>("""{"isSome":true,"value":1}""", options));
        Assert.Equal(Either<int, string>.Left(1), JsonSerializer.Deserialize<Either<int, string>>("""{"isLeft":true,"left":1}""", options));
        Assert.Equal(Union<int, string>.Second("ok"), JsonSerializer.Deserialize<Union<int, string>>("""{"isFirst":false,"second":"ok"}""", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Option<int>>("""{"isSome":false,"value":1}""", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Either<int, string>>("""{"isLeft":true,"left":1,"left":2}""", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Union<int, string>>("""{"isFirst":true,"first":1,"first":2}""", options));
    }

    /// <summary>Registration composes with Result without adding duplicate Union factories.</summary>
    [Fact]
    public void Registration_ShouldComposeWithoutDuplicates()
    {
        var options = new JsonSerializerOptions().AddResulTusConverters()
            .AddResulTusUnionConverters(UnionJsonReadOptions.Strict);
        Assert.Same(options, options.AddResulTusUnionConverters(UnionJsonReadOptions.Strict));
        Assert.Single(options.Converters.OfType<UnionJsonConverterFactory>());
        Assert.Throws<InvalidOperationException>(() => options.AddResulTusUnionConverters());
        var result = Result<Option<int>>.Success(Option<int>.Some(42));
        var json = JsonSerializer.Serialize(result, options);
        Assert.Equal(result, JsonSerializer.Deserialize<Result<Option<int>>>(json, options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Option<int>>(
            """{"isSome":true,"value":1,"value":2}""", options));
    }

    /// <summary>Invalid policy bits are rejected before registration changes the options.</summary>
    [Fact]
    public void ReadOptions_ShouldRejectInvalidBits()
    {
        var invalid = (UnionJsonReadOptions)128;
        var options = new JsonSerializerOptions();
        Assert.Throws<ArgumentOutOfRangeException>(() => options.AddResulTusUnionConverters(invalid));
        Assert.Empty(options.Converters);
        Assert.Throws<ArgumentOutOfRangeException>(() => new UnionJsonConverterFactory(invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OptionJsonConverter<int>(invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => new EitherJsonConverter<int, string>(invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => new UnionJsonConverter<int, string>(invalid));
    }

    private sealed class CountingIntConverter : JsonConverter<int>
    {
        public int ReadCount { get; private set; }

        public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            ReadCount++;
            return reader.GetInt32();
        }

        public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options)
            => writer.WriteNumberValue(value);
    }
}
