// Copyright (c) ResulTus. All rights reserved.

using System.Globalization;
using BenchmarkDotNet.Attributes;
using ResulTus.Mapper;

namespace ResulTus.Benchmarks;

[MemoryDiagnoser]
public class FallibleMapperBenchmark
{
    private readonly FallibleBenchmarkMapper _mapper = new();
    private ParseSource _source = null!;

    // Success, invalid first field, invalid last field (after the first conversion).
    [Params("Success", "EarlyFailure", "LateFailure")]
    public string Scenario { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _source = Scenario switch
        {
            "Success" => new("42", "17"),
            "EarlyFailure" => new("bad", "17"),
            "LateFailure" => new("42", "bad"),
            _ => throw new InvalidOperationException("Unknown mapping scenario."),
        };
        var generated = Generated();
        var manual = HandWritten();
        if (Scenario == "Success")
        {
            if (!generated.TryGetValue(out var actual) || !manual.TryGetValue(out var expected) ||
                actual != new ParseDestination(42, 17) || actual != expected)
                throw new InvalidOperationException("Fallible mapper success fixture mismatch.");
        }
        else if (!generated.TryGetError(out var actualError) || !manual.TryGetError(out var expectedError) ||
                 actualError != FallibleBenchmarkMapper.InvalidNumber || actualError != expectedError)
        {
            throw new InvalidOperationException("Fallible mapper error fixture mismatch.");
        }
    }

    // Result is returned to the harness, including the allocated destination on success.
    [Benchmark(Baseline = true)]
    public Result<ParseDestination> HandWritten()
    {
        var first = FallibleBenchmarkMapper.ParseNumber(_source.First);
        if (!first.TryGetValue(out var firstValue, out var firstError))
            return Result<ParseDestination>.Failure(firstError);
        var last = FallibleBenchmarkMapper.ParseNumber(_source.Last);
        if (!last.TryGetValue(out var lastValue, out var lastError))
            return Result<ParseDestination>.Failure(lastError);
        return Result<ParseDestination>.Success(new(firstValue, lastValue));
    }

    [Benchmark]
    public Result<ParseDestination> Generated() => _mapper.Map(_source);
}

public sealed record ParseSource(string First, string Last);
public sealed record ParseDestination(int First, int Last);

[ResulTus.Mapper.Mapper]
public partial class FallibleBenchmarkMapper
{
    internal static readonly Error InvalidNumber = Error.Validation("INVALID_NUMBER");

    [MapFallible]
    public partial Result<ParseDestination> Map(ParseSource source);

    [MapConverter]
    private static Result<int> Parse(string input) => ParseNumber(input);

    internal static Result<int> ParseNumber(string input)
        => int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? Result<int>.Success(value)
            : Result<int>.Failure(InvalidNumber);
}
