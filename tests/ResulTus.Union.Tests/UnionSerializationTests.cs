// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using ResulTus.Union.Serialization;

namespace ResulTus.Union.Tests;

/// <summary>Fixed wire shapes, strict reading and AOT metadata paths of the JSON converters.</summary>
public class UnionSerializationTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddResulTusUnionConverters();

    /// <summary>GIVEN options with union converters THEN Option uses the fixed wire shape both ways.</summary>
    [Fact]
    public void Option_ShouldRoundTripWithFixedWireShape()
    {
        JsonSerializer.Serialize(Option<int>.Some(42), Options)
            .Should().Be("""{"isSome":true,"value":42}""");
        JsonSerializer.Deserialize<Option<int>>("""{"isSome":true,"value":42}""", Options)
            .Should().Be(Option<int>.Some(42));

        JsonSerializer.Serialize(Option<int>.None, Options)
            .Should().Be("""{"isSome":false}""");
        JsonSerializer.Deserialize<Option<int>>("""{"isSome":false}""", Options)
            .Should().Be(Option<int>.None);
    }

    /// <summary>GIVEN a null reference payload THEN Option round-trips Some(null) distinctly from None.</summary>
    [Fact]
    public void Option_ShouldRoundTripNullPayload()
    {
        JsonSerializer.Serialize(Option<string>.Some(null!), Options)
            .Should().Be("""{"isSome":true,"value":null}""");

        var back = JsonSerializer.Deserialize<Option<string>>("""{"isSome":true,"value":null}""", Options);
        back.IsSome.Should().BeTrue();
        back.TryGetValue(out var value).Should().BeTrue();
        value.Should().BeNull();
    }

    /// <summary>GIVEN options with union converters THEN Either uses the fixed wire shape both ways.</summary>
    [Fact]
    public void Either_ShouldRoundTripWithFixedWireShape()
    {
        JsonSerializer.Serialize(Either<int, string>.Left(7), Options)
            .Should().Be("""{"isLeft":true,"left":7}""");
        JsonSerializer.Deserialize<Either<int, string>>("""{"isLeft":true,"left":7}""", Options)
            .Should().Be(Either<int, string>.Left(7));

        JsonSerializer.Serialize(Either<int, string>.Right("ok"), Options)
            .Should().Be("""{"isLeft":false,"right":"ok"}""");
        JsonSerializer.Deserialize<Either<int, string>>("""{"isLeft":false,"right":"ok"}""", Options)
            .Should().Be(Either<int, string>.Right("ok"));
    }

    /// <summary>GIVEN options with union converters THEN Union uses the fixed wire shape both ways.</summary>
    [Fact]
    public void Union_ShouldRoundTripWithFixedWireShape()
    {
        JsonSerializer.Serialize(Union<int, string>.First(3), Options)
            .Should().Be("""{"isFirst":true,"first":3}""");
        JsonSerializer.Deserialize<Union<int, string>>("""{"isFirst":true,"first":3}""", Options)
            .Should().Be(Union<int, string>.First(3));

        JsonSerializer.Serialize(Union<int, string>.Second("ok"), Options)
            .Should().Be("""{"isFirst":false,"second":"ok"}""");
        JsonSerializer.Deserialize<Union<int, string>>("""{"isFirst":false,"second":"ok"}""", Options)
            .Should().Be(Union<int, string>.Second("ok"));
    }

    /// <summary>GIVEN properties in any order and unknown members THEN reading still succeeds.</summary>
    [Fact]
    public void Reading_ShouldNotDependOnOrderAndShouldSkipUnknownProperties()
    {
        JsonSerializer.Deserialize<Option<int>>("""{"extra":{"nested":[1,2]},"value":42,"isSome":true}""", Options)
            .Should().Be(Option<int>.Some(42));

        JsonSerializer.Deserialize<Either<int, string>>("""{"right":"ok","extra":true,"isLeft":false}""", Options)
            .Should().Be(Either<int, string>.Right("ok"));

        JsonSerializer.Deserialize<Union<int, string>>("""{"second":"ok","extra":0,"isFirst":false}""", Options)
            .Should().Be(Union<int, string>.Second("ok"));
    }

    /// <summary>GIVEN malformed Option documents THEN reading throws <see cref="JsonException"/>.</summary>
    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"isSome":true}""")]
    [InlineData("""{"isSome":1}""")]
    [InlineData("""{"isSome":false,"isSome":true}""")]
    public void Option_ShouldRejectMalformedDocuments(string json)
        => FluentActions.Invoking(() => JsonSerializer.Deserialize<Option<int>>(json, Options))
            .Should().Throw<JsonException>();

    /// <summary>GIVEN malformed Either documents THEN reading throws <see cref="JsonException"/>.</summary>
    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"isLeft":true}""")]
    [InlineData("""{"isLeft":false}""")]
    [InlineData("""{"isLeft":"yes","left":1}""")]
    [InlineData("""{"isLeft":true,"left":1,"right":"x"}""")]
    [InlineData("""{"isLeft":false,"left":1}""")]
    [InlineData("""{"isLeft":true,"right":"x"}""")]
    public void Either_ShouldRejectMalformedDocuments(string json)
        => FluentActions.Invoking(() => JsonSerializer.Deserialize<Either<int, string>>(json, Options))
            .Should().Throw<JsonException>();

    /// <summary>GIVEN malformed Union documents THEN reading throws <see cref="JsonException"/>.</summary>
    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"isFirst":true}""")]
    [InlineData("""{"isFirst":false}""")]
    [InlineData("""{"isFirst":"yes","first":1}""")]
    [InlineData("""{"isFirst":true,"first":1,"second":"x"}""")]
    [InlineData("""{"isFirst":false,"first":1}""")]
    [InlineData("""{"isFirst":true,"second":"x"}""")]
    public void Union_ShouldRejectMalformedDocuments(string json)
        => FluentActions.Invoking(() => JsonSerializer.Deserialize<Union<int, string>>(json, Options))
            .Should().Throw<JsonException>();

    /// <summary>GIVEN a naming policy THEN the union converters keep their fixed camelCase shape.</summary>
    [Fact]
    public void Converters_ShouldIgnoreTheNamingPolicy()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        }.AddResulTusUnionConverters();

        JsonSerializer.Serialize(Option<int>.Some(1), options)
            .Should().Be("""{"isSome":true,"value":1}""");
        JsonSerializer.Serialize(Either<int, string>.Left(1), options)
            .Should().Be("""{"isLeft":true,"left":1}""");
        JsonSerializer.Serialize(Union<int, string>.Second("x"), options)
            .Should().Be("""{"isFirst":false,"second":"x"}""");
    }

    /// <summary>GIVEN the converter factory THEN it recognizes exactly the three union type definitions.</summary>
    [Fact]
    public void Factory_ShouldRecognizeTheUnionShapes()
    {
        var factory = new UnionJsonConverterFactory();

        factory.CanConvert(typeof(Option<int>)).Should().BeTrue();
        factory.CanConvert(typeof(Either<int, string>)).Should().BeTrue();
        factory.CanConvert(typeof(Union<int, string>)).Should().BeTrue();

        factory.CanConvert(typeof(int)).Should().BeFalse();
        factory.CanConvert(typeof(string)).Should().BeFalse();
        factory.CanConvert(typeof(Result<int>)).Should().BeFalse();
        factory.CanConvert(typeof(List<Option<int>>)).Should().BeFalse();

        FluentActions.Invoking(() => factory.CanConvert(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN a JsonSerializerOptions WHEN registering THEN the same instance gains the factory.</summary>
    [Fact]
    public void OptionsExtension_ShouldRegisterTheFactory()
    {
        var options = new JsonSerializerOptions();

        options.AddResulTusUnionConverters().Should().BeSameAs(options);
        options.Converters.Should().ContainSingle(converter => converter is UnionJsonConverterFactory);

        FluentActions.Invoking(() => UnionJsonSerializerOptionsExtensions.AddResulTusUnionConverters(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN source-generated metadata WHEN converters are built with it THEN round-trips stay AOT-safe.</summary>
    [Fact]
    public void Converters_ShouldUseSourceGeneratedMetadata()
    {
        var context = UnionTestJsonContext.Default;

        var optionOptions = new JsonSerializerOptions();
        optionOptions.Converters.Add(new OptionJsonConverter<int>(context.Int32));
        JsonSerializer.Serialize(Option<int>.Some(42), optionOptions)
            .Should().Be("""{"isSome":true,"value":42}""");
        JsonSerializer.Deserialize<Option<int>>("""{"isSome":true,"value":42}""", optionOptions)
            .Should().Be(Option<int>.Some(42));

        var optionStringOptions = new JsonSerializerOptions();
        optionStringOptions.Converters.Add(new OptionJsonConverter<string>(context.String));
        JsonSerializer.Serialize(Option<string>.Some(null!), optionStringOptions)
            .Should().Be("""{"isSome":true,"value":null}""");
        var someNull = JsonSerializer.Deserialize<Option<string>>(
            """{"isSome":true,"value":null}""", optionStringOptions);
        someNull.IsSome.Should().BeTrue();

        var eitherOptions = new JsonSerializerOptions();
        eitherOptions.Converters.Add(new EitherJsonConverter<int, string>(context.Int32, context.String));
        JsonSerializer.Serialize(Either<int, string>.Right("ok"), eitherOptions)
            .Should().Be("""{"isLeft":false,"right":"ok"}""");
        JsonSerializer.Deserialize<Either<int, string>>("""{"isLeft":true,"left":7}""", eitherOptions)
            .Should().Be(Either<int, string>.Left(7));

        var unionOptions = new JsonSerializerOptions();
        unionOptions.Converters.Add(new UnionJsonConverter<int, string>(context.Int32, context.String));
        JsonSerializer.Serialize(Union<int, string>.First(3), unionOptions)
            .Should().Be("""{"isFirst":true,"first":3}""");
        JsonSerializer.Deserialize<Union<int, string>>("""{"isFirst":false,"second":"ok"}""", unionOptions)
            .Should().Be(Union<int, string>.Second("ok"));
    }

    /// <summary>Compatibility readers accept repeated discriminants and retain the final choice.</summary>
    [Fact]
    public void CompatibleReaders_ShouldHonorLastDiscriminant()
    {
        JsonSerializer.Deserialize<Option<int>>("""{"isSome":true,"value":7,"isSome":false}""", Options)
            .Should().Be(Option<int>.None);
        JsonSerializer.Deserialize<Either<int, string>>("""{"isLeft":false,"isLeft":true,"left":1,"left":2}""", Options)
            .Should().Be(Either<int, string>.Left(2));
        JsonSerializer.Deserialize<Union<int, string>>("""{"isFirst":true,"isFirst":false,"second":"last"}""", Options)
            .Should().Be(Union<int, string>.Second("last"));
    }

    /// <summary>Even an ignored Option payload must be readable by the payload converter.</summary>
    [Fact]
    public void None_ShouldStillReadSuppliedPayload()
    {
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<Option<int>>("""{"isSome":false,"value":"invalid"}""", Options));
    }

    /// <summary>GIVEN converter constructors WHEN metadata arguments are null THEN they throw.</summary>
    [Fact]
    public void MetadataConstructors_ShouldRejectNull()
    {
        var context = UnionTestJsonContext.Default;

        FluentActions.Invoking(() => new OptionJsonConverter<int>(null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new EitherJsonConverter<int, string>(null!, context.String))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new EitherJsonConverter<int, string>(context.Int32, null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new UnionJsonConverter<int, string>(null!, context.String))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new UnionJsonConverter<int, string>(context.Int32, null!))
            .Should().Throw<ArgumentNullException>();
    }
}

[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(string))]
internal sealed partial class UnionTestJsonContext : JsonSerializerContext;
