// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Attributes;
using ErrorOr;
using FluentResults;
using ResulTus;
using ZeroResult;
using ZeroResult.Errors;

namespace ResulTus.Benchmarks;

/// <summary>
/// Benchmarks focused on observable memory allocation characteristics.
/// Generic success/failure rows use the same fixed input and an escaping result; the bare error is a separate operation.
/// </summary>
[MemoryDiagnoser]
public class AllocationBenchmark
{
    // Inputs are identical across comparable rows and prepared outside measured methods.
    private readonly int _value = 42;
    private readonly string _code = "resource.missing";
    private readonly string _message = "Resource was not found.";

    // Each result escapes through its own concrete, strongly typed field. No boxing,
    // consumer/accessor work or dynamic message allocation is included in the timed path.
    private Error _bareError;
    private Result<int> _rtSuccess;
    private Result<int> _rtFailure;
    private FluentResults.Result<int> _fluentSuccess = null!;
    private ErrorOr<int> _errorOrSuccess;
    private ZeroResult.Result<int, SingleError> _zeroSuccess;
    private ZeroResult.Result<int, SingleError> _zeroFailure;

    /// <summary>Executes every fixture once and verifies the state and payload before timing.</summary>
    [GlobalSetup]
    public void Setup()
    {
        Error_NotFound_Allocation();
        ResulTus_Success_Allocation();
        ResulTus_Failure_Allocation();
        FluentResults_Success_Allocation();
        ErrorOr_Success_Allocation();
        ZeroResult_Success_Allocation();
        ZeroResult_Failure_Allocation();

        VerifySinks();
    }

    /// <summary>Reads the escaped results after the timed work has completed.</summary>
    [GlobalCleanup]
    public void Cleanup() => VerifySinks();

    private void VerifySinks()
    {
        Require(IsExpectedError(_bareError), nameof(Error_NotFound_Allocation));
        Require(_rtSuccess.IsSuccess && _rtSuccess.GetValueOrDefault() == _value, nameof(ResulTus_Success_Allocation));
        Require(_rtFailure.TryGetError(out var rtError) && IsExpectedError(rtError), nameof(ResulTus_Failure_Allocation));
        Require(_fluentSuccess.IsSuccess && _fluentSuccess.Value == _value, nameof(FluentResults_Success_Allocation));
        Require(!_errorOrSuccess.IsError && _errorOrSuccess.Value == _value, nameof(ErrorOr_Success_Allocation));
        Require(_zeroSuccess.IsSuccess && _zeroSuccess.Value == _value, nameof(ZeroResult_Success_Allocation));
        Require(_zeroFailure.IsFailure && _zeroFailure.Error.Message == _message, nameof(ZeroResult_Failure_Allocation));
    }

    private bool IsExpectedError(Error error) =>
        error.Type == ErrorType.NotFound && error.Code == _code && error.Message == _message;

    private static void Require(bool condition, string row)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Unexpected benchmark result: {row}.");
        }
    }

    /// <summary>
    /// Measures allocation for the bare <see cref="Error.NotFound"/> value with an already-created message.
    /// </summary>
    [Benchmark]
    public void Error_NotFound_Allocation()
        => _bareError = Error.NotFound(_code, _message);

    /// <summary>
    /// ResulTus <c>Result&lt;int&gt;.Success(42)</c> — should allocate 0 bytes (value-type result, no boxing).
    /// </summary>
    [Benchmark]
    public void ResulTus_Success_Allocation()
        => _rtSuccess = Result<int>.Success(_value);

    /// <summary>
    /// ResulTus generic failure with the same prebuilt message as the other failure rows.
    /// The earlier unit-failure row was a different, non-escaping workload.
    /// </summary>
    [Benchmark]
    public void ResulTus_Failure_Allocation()
        => _rtFailure = Result<int>.Failure(Error.NotFound(_code, _message));

    /// <summary>
    /// FluentResults <c>Result.Ok(42)</c> — class-based result, expects heap allocation.
    /// </summary>
    [Benchmark]
    public void FluentResults_Success_Allocation()
        => _fluentSuccess = FluentResults.Result.Ok(_value);

    /// <summary>
    /// ErrorOr <c>ErrorOrFactory.From(42)</c> — value-type result, should allocate 0 bytes.
    /// </summary>
    [Benchmark]
    public void ErrorOr_Success_Allocation()
        => _errorOrSuccess = ErrorOrFactory.From<int>(_value);

    // ── ZeroResult ─────────────────────────────────────────────────────

    /// <summary>
    /// ZeroResult <c>Result.Success&lt;int, SingleError&gt;(42)</c> — should allocate 0 bytes.
    /// </summary>
    [Benchmark]
    public void ZeroResult_Success_Allocation()
        => _zeroSuccess = ZeroResult.Result.Success<int, SingleError>(_value);

    /// <summary>
    /// ZeroResult generic failure with a new SingleError and the same prebuilt message.
    /// </summary>
    [Benchmark]
    public void ZeroResult_Failure_Allocation()
        => _zeroFailure = ZeroResult.Result.Failure<int, SingleError>(new SingleError(_message));
}
