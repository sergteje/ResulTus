// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Attributes;
using ResulTus;
using ResulTus.Contracts;
using ResulTus.Validation;

namespace ResulTus.Benchmarks;

/// <summary>Measures the fluent validation path for a small two-property model.</summary>
[MemoryDiagnoser]
public class ContractFluentBenchmark
{
    private readonly SampleValidator _validator = new();
    private Sample _valid = null!;
    private Sample _invalid = null!;
    private Result<Sample, ValidationErrors> _sink;

    /// <summary>Creates valid and invalid models outside the measured operation.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _valid = new Sample("Ann", "ann@example.test");
        _invalid = new Sample("", "not-an-email");
    }

    /// <summary>Reads the last result so the validation work remains observable.</summary>
    [GlobalCleanup]
    public void Cleanup() => _ = _sink.IsSuccess;

    /// <summary>Validates a model with no failures.</summary>
    [Benchmark]
    public void ValidateSuccess() => _sink = _validator.Validate(_valid);

    /// <summary>Validates a model with two failures.</summary>
    [Benchmark]
    public void ValidateFailure() => _sink = _validator.Validate(_invalid);

    private sealed record Sample(string? Name, string? Email);

    private sealed class SampleValidator : ContractValidator<Sample>
    {
        public SampleValidator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(20);
            RuleFor(x => x.Email).NotEmpty().EmailAddress();
        }
    }
}
