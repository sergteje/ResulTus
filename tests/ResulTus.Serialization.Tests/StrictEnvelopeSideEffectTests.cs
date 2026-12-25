// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace ResulTus.Serialization.Tests;

/// <summary>Strict preflight must reject malformed envelopes before payload conversion.</summary>
public class StrictEnvelopeSideEffectTests
{
    /// <summary>Late invalid fields must not run a user payload converter, even in the metadata path.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void StrictPreflight_ShouldNotInvokePayloadConverter(bool metadata, bool typed)
    {
        var counter = new CountingStringConverter();
        foreach (var strict in new[] { false, true })
        {
            var options = new JsonSerializerOptions();
            if (metadata)
            {
                var payloadOptions = new JsonSerializerOptions();
                payloadOptions.Converters.Add(counter);
                var context = new ResultConverterTestContext(payloadOptions);
                options.Converters.Add(new ResultJsonConverter<string>(context.String, strict));
                options.Converters.Add(new ResultJsonConverter<string, string>(context.String, context.String, strict));
            }
            else
            {
                options.Converters.Add(counter);
                options.AddResulTusConverters(strictValidation: strict);
            }

            var json = new[]
            {
                """{"isSuccess":true,"value":"first","value":"last"}""",
                """{"isSuccess":true,"value":"first","unknown":1}""",
                typed
                    ? """{"isSuccess":true,"value":"first","error":"bad"}"""
                    : """{"isSuccess":true,"value":"first","error":{"code":"bad","type":"Failure"}}""",
            };
            foreach (var input in json)
            {
                counter.Reads = 0;
                if (strict)
                {
                    Assert.Throws<JsonException>(() => Deserialize(input, options, typed));
                    counter.Reads.Should().Be(0);
                }
                else
                {
                    Deserialize(input, options, typed).Should().BeTrue();
                    counter.Reads.Should().BeGreaterThan(0);
                }
            }

            counter.Reads = 0;
            Deserialize("""{"value":"valid","isSuccess":true}""", options, typed).Should().BeTrue();
            counter.Reads.Should().Be(1);
        }
    }

    /// <summary>Strict validation applies to the envelope, leaving nested Error semantics intact.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NestedError_ShouldKeepLastCode(bool strict)
    {
        var options = new JsonSerializerOptions().AddResulTusConverters(strictValidation: strict);
        var result = JsonSerializer.Deserialize<Result<string>>(
            """{"isSuccess":false,"error":{"code":"first","type":"Failure","code":"last"}}""", options);
        result.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("last");
    }

    private static bool Deserialize(string json, JsonSerializerOptions options, bool typed)
        => typed
            ? JsonSerializer.Deserialize<Result<string, string>>(json, options).IsSuccess
            : JsonSerializer.Deserialize<Result<string>>(json, options).IsSuccess;

    private sealed class CountingStringConverter : JsonConverter<string>
    {
        internal int Reads { get; set; }

        public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            Reads++;
            return reader.GetString()!;
        }

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
            => writer.WriteStringValue(value);
    }
}
