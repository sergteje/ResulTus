// Copyright (c) ResulTus. All rights reserved.

#pragma warning disable IL2026, IL3050 // The ambient registration path is intentionally measured.

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using BenchmarkDotNet.Attributes;
using ResulTus.Serialization;

namespace ResulTus.Benchmarks;

/// <summary>Paired successful reads of identical UTF-8 input under compatible and strict readers.</summary>
[MemoryDiagnoser]
public class StrictEnvelopeReadBenchmark
{
    private Func<bool> _compatible = null!;
    private Func<bool> _strict = null!;

    public static IEnumerable<string> Scenarios =>
        ["UnitSuccess", "UnitFailure", "GenericSmall", "GenericMedium", "GenericLarge",
         "GenericFailure", "GenericNull", "Nested", "TypedSuccess", "TypedFailure", "TypedNull"];

    [ParamsSource(nameof(Scenarios))]
    public string Scenario { get; set; } = null!;

    [Params(false, true)]
    public bool SourceGenerated { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        switch (Scenario)
        {
            case "UnitSuccess": Prepare(Result.Success(), result => result.IsSuccess); break;
            case "UnitFailure": Prepare(Result.Failure(Error.Failure("bad", "failed")), result => result.IsSuccess); break;
            case "GenericSmall": Prepare(Result<string>.Success("small"), result => result.IsSuccess); break;
            case "GenericMedium": Prepare(Result<string[]>.Success(CreateArray(32)), result => result.IsSuccess, reverseOrder: true); break;
            case "GenericLarge": Prepare(Result<string[]>.Success(CreateArray(1024)), result => result.IsSuccess); break;
            case "GenericFailure": Prepare(Result<string>.Failure(Error.Failure("bad", "failed")), result => result.IsSuccess, reverseOrder: true); break;
            case "GenericNull": Prepare(Result<string>.Success(null!), result => result.IsSuccess); break;
            case "Nested": Prepare(Result<Result<string>>.Success(Result<string>.Success("nested")), result => result.IsSuccess, reverseOrder: true); break;
            case "TypedSuccess": Prepare(Result<string, string>.Success("small"), result => result.IsSuccess); break;
            case "TypedFailure": Prepare(Result<string, string>.Failure("failed"), result => result.IsSuccess, reverseOrder: true); break;
            case "TypedNull": Prepare(Result<string, string>.Success(null!), result => result.IsSuccess); break;
            default: throw new InvalidOperationException($"Unknown scenario {Scenario}.");
        }
    }

    [Benchmark(Baseline = true)]
    public bool Compatible() => _compatible();

    [Benchmark]
    public bool Strict() => _strict();

    private void Prepare<T>(T expected, Func<T, bool> success, bool reverseOrder = false)
    {
        var compatible = StrictEnvelopeBenchmarkInput.Options(SourceGenerated, strict: false);
        var strict = StrictEnvelopeBenchmarkInput.Options(SourceGenerated, strict: true);
        var canonical = JsonSerializer.SerializeToUtf8Bytes(expected, compatible);
        var payload = reverseOrder ? StrictEnvelopeBenchmarkInput.ReverseEnvelope(canonical) : canonical;

        // Warm both option graphs and compare the actual round-trip bytes, not just IsSuccess.
        // Also assert the writers did not diverge. All encoding, comparison and setup precede timing.
        foreach (var options in new[] { compatible, strict })
        {
            if (!JsonSerializer.SerializeToUtf8Bytes(expected, options).AsSpan().SequenceEqual(canonical)
                || !JsonSerializer.SerializeToUtf8Bytes(JsonSerializer.Deserialize<T>(payload, options), options)
                    .AsSpan().SequenceEqual(canonical))
            {
                throw new InvalidOperationException($"Fixture {Scenario} changed semantics.");
            }
        }

        _compatible = () => success(JsonSerializer.Deserialize<T>(payload, compatible)!);
        _strict = () => success(JsonSerializer.Deserialize<T>(payload, strict)!);
        Console.WriteLine($"{Scenario}: {payload.Length} UTF-8 bytes; source-generated={SourceGenerated}");
    }

    internal static string[] CreateArray(int count) => Enumerable.Repeat("representative", count).ToArray();
}

/// <summary>Malformed envelopes are measured separately; rejection includes exception cost.</summary>
[MemoryDiagnoser]
public class StrictEnvelopeInvalidBenchmark
{
    private byte[] _payload = [];
    private JsonSerializerOptions _compatible = null!;
    private JsonSerializerOptions _strict = null!;

    public static IEnumerable<string> Scenarios => ["LateDuplicate", "LateUnknown", "Contradictory"];

    [ParamsSource(nameof(Scenarios))]
    public string Scenario { get; set; } = null!;

    [Params(false, true)]
    public bool SourceGenerated { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _compatible = StrictEnvelopeBenchmarkInput.Options(SourceGenerated, strict: false);
        _strict = StrictEnvelopeBenchmarkInput.Options(SourceGenerated, strict: true);
        var canonical = JsonSerializer.Serialize(Result<string[]>.Success(StrictEnvelopeReadBenchmark.CreateArray(1024)), _compatible);
        var extra = Scenario switch
        {
            "LateDuplicate" => ",\"isSuccess\":true}",
            "LateUnknown" => ",\"unknown\":1}",
            "Contradictory" => ",\"error\":{\"code\":\"bad\",\"message\":\"failed\",\"type\":\"Failure\"}}",
            _ => throw new InvalidOperationException($"Unknown scenario {Scenario}."),
        };
        _payload = Encoding.UTF8.GetBytes(canonical[..^1] + extra);
        if (!CompatibleAccept() || !StrictReject())
            throw new InvalidOperationException($"Invalid fixture {Scenario} did not distinguish the readers.");

        Console.WriteLine($"{Scenario}: {_payload.Length} UTF-8 bytes; source-generated={SourceGenerated}");
    }

    [Benchmark]
    public bool CompatibleAccept()
        => JsonSerializer.Deserialize<Result<string[]>>(_payload, _compatible).IsSuccess;

    [Benchmark]
    public bool StrictReject()
    {
        try
        {
            _ = JsonSerializer.Deserialize<Result<string[]>>(_payload, _strict);
            return false;
        }
        catch (JsonException)
        {
            return true;
        }
    }
}

internal static class StrictEnvelopeBenchmarkInput
{
    internal static JsonSerializerOptions Options(bool sourceGenerated, bool strict)
    {
        if (!sourceGenerated)
            return new JsonSerializerOptions().AddResulTusConverters(strictValidation: strict);

        var context = StrictEnvelopeBenchmarkContext.Default;
        // The metadata for the nested payload must itself use the matching inner converter.
        var nestedOptions = new JsonSerializerOptions();
        nestedOptions.Converters.Add(new ResultJsonConverter<string>(context.String, strict));
        var nestedContext = new StrictEnvelopeBenchmarkContext(nestedOptions);
        var nestedTypeInfo = (JsonTypeInfo<Result<string>>)nestedContext.GetTypeInfo(typeof(Result<string>))!;

        var options = new JsonSerializerOptions { TypeInfoResolver = context };
        options.Converters.Add(new UnitResultJsonConverter(strict));
        options.Converters.Add(new ResultJsonConverter<string>(context.String, strict));
        options.Converters.Add(new ResultJsonConverter<string[]>((JsonTypeInfo<string[]>)context.GetTypeInfo(typeof(string[]))!, strict));
        options.Converters.Add(new ResultJsonConverter<Result<string>>(nestedTypeInfo, strict));
        options.Converters.Add(new ResultJsonConverter<string, string>(context.String, context.String, strict));
        return options;
    }

    internal static byte[] ReverseEnvelope(byte[] canonical)
    {
        using var document = JsonDocument.Parse(canonical);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var property in document.RootElement.EnumerateObject().Reverse())
                property.WriteTo(writer);
            writer.WriteEndObject();
        }
        return stream.ToArray();
    }
}

[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(Result))]
[JsonSerializable(typeof(Result<string>))]
[JsonSerializable(typeof(Result<string[]>))]
[JsonSerializable(typeof(Result<Result<string>>))]
[JsonSerializable(typeof(Result<string, string>))]
internal partial class StrictEnvelopeBenchmarkContext : JsonSerializerContext
{
}

#pragma warning restore IL2026, IL3050
