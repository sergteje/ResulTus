// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Attributes;
using CSharpFunctionalExtensions;
using ErrorOr;
using FluentResults;
using ResulTus;
using ZeroResult;
using ZeroResult.Errors;

namespace ResulTus.Benchmarks;

/// <summary>
/// Benchmarks comparing observable creation of success and failure results across libraries.
/// The result escapes to a typed sink; the fixed inputs and untimed verification are shared in purpose.
/// </summary>
[MemoryDiagnoser]
public class ResultCreationBenchmark
{
    // Inputs are identical across comparable rows and prepared outside measured methods.
    private readonly int _value = 42;
    private readonly string _code = "resource.missing";
    private readonly string _message = "Resource was not found.";

    // Each result escapes through its own concrete, strongly typed field. No boxing,
    // consumer/accessor work or dynamic message allocation is included in the timed path.
    private Result<int> _rtSuccess;
    private Result<int> _rtFailure;
    private Result<int> _rtImplicitValue;
    private Result<int> _rtImplicitError;
    private FluentResults.Result<int> _fluentSuccess = null!;
    private FluentResults.Result<int> _fluentFailure = null!;
    private ErrorOr<int> _errorOrSuccess;
    private ErrorOr<int> _errorOrFailure;
    private CSharpFunctionalExtensions.Result<int> _cfeSuccess;
    private CSharpFunctionalExtensions.Result<int> _cfeFailure;
    private ZeroResult.Result<int, SingleError> _zeroSuccess;
    private ZeroResult.Result<int, SingleError> _zeroFailure;

    /// <summary>Executes every fixture once and verifies the state and payload before timing.</summary>
    [GlobalSetup]
    public void Setup()
    {
        ResulTus_Create_Success();
        ResulTus_Create_Failure();
        ResulTus_Create_Implicit_From_Value();
        ResulTus_Create_Implicit_From_Error();
        FluentResults_Create_Success();
        FluentResults_Create_Failure();
        ErrorOr_Create_Success();
        ErrorOr_Create_Failure();
        CSharpFunctionalExtensions_Create_Success();
        CSharpFunctionalExtensions_Create_Failure();
        ZeroResult_Create_Success();
        ZeroResult_Create_Failure();

        VerifySinks();
    }

    /// <summary>Reads the escaped results after the timed work has completed.</summary>
    [GlobalCleanup]
    public void Cleanup() => VerifySinks();

    private void VerifySinks()
    {
        Require(_rtSuccess.IsSuccess && _rtSuccess.GetValueOrDefault() == _value, nameof(ResulTus_Create_Success));
        Require(_rtFailure.TryGetError(out var rtError) && IsExpectedError(rtError), nameof(ResulTus_Create_Failure));
        Require(_rtImplicitValue.IsSuccess && _rtImplicitValue.GetValueOrDefault() == _value, nameof(ResulTus_Create_Implicit_From_Value));
        Require(_rtImplicitError.TryGetError(out var implicitError) && IsExpectedError(implicitError), nameof(ResulTus_Create_Implicit_From_Error));
        Require(_fluentSuccess.IsSuccess && _fluentSuccess.Value == _value, nameof(FluentResults_Create_Success));
        Require(_fluentFailure.IsFailed && _fluentFailure.Errors.Count == 1 && _fluentFailure.Errors[0].Message == _message, nameof(FluentResults_Create_Failure));
        Require(!_errorOrSuccess.IsError && _errorOrSuccess.Value == _value, nameof(ErrorOr_Create_Success));
        Require(_errorOrFailure.IsError && _errorOrFailure.FirstError.Code == _code && _errorOrFailure.FirstError.Description == _message, nameof(ErrorOr_Create_Failure));
        Require(_cfeSuccess.IsSuccess && _cfeSuccess.Value == _value, nameof(CSharpFunctionalExtensions_Create_Success));
        Require(_cfeFailure.IsFailure && _cfeFailure.Error == _message, nameof(CSharpFunctionalExtensions_Create_Failure));
        Require(_zeroSuccess.IsSuccess && _zeroSuccess.Value == _value, nameof(ZeroResult_Create_Success));
        Require(_zeroFailure.IsFailure && _zeroFailure.Error.Message == _message, nameof(ZeroResult_Create_Failure));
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

    // ── ResulTus ──────────────────────────────────────────────────────

    /// <summary>
    /// Creates a successful <see cref="Result{T}"/> via the static factory.
    /// </summary>
    [Benchmark]
    public void ResulTus_Create_Success()
        => _rtSuccess = Result<int>.Success(_value);

    /// <summary>
    /// Creates a failed <see cref="Result{T}"/> via the static factory.
    /// </summary>
    [Benchmark]
    public void ResulTus_Create_Failure()
        => _rtFailure = Result<int>.Failure(Error.NotFound(_code, _message));

    /// <summary>
    /// Creates a successful <see cref="Result{T}"/> via implicit conversion from value.
    /// </summary>
    [Benchmark]
    public void ResulTus_Create_Implicit_From_Value()
        => _rtImplicitValue = _value;

    /// <summary>
    /// Creates a failed <see cref="Result{T}"/> via implicit conversion from <see cref="Error"/>.
    /// </summary>
    [Benchmark]
    public void ResulTus_Create_Implicit_From_Error()
        => _rtImplicitError = Error.NotFound(_code, _message);

    // ── FluentResults ─────────────────────────────────────────────────

    /// <summary>
    /// Creates a successful FluentResults result via <c>Result.Ok</c>.
    /// </summary>
    [Benchmark]
    public void FluentResults_Create_Success()
        => _fluentSuccess = FluentResults.Result.Ok(_value);

    /// <summary>
    /// Creates a failed FluentResults result via <c>Result.Fail</c>.
    /// </summary>
    [Benchmark]
    public void FluentResults_Create_Failure()
        => _fluentFailure = FluentResults.Result.Fail<int>(_message);

    // ── ErrorOr ───────────────────────────────────────────────────────

    /// <summary>
    /// Creates a successful <see cref="ErrorOr{T}"/> via <c>ErrorOrFactory.From</c>.
    /// </summary>
    [Benchmark]
    public void ErrorOr_Create_Success()
        => _errorOrSuccess = ErrorOrFactory.From<int>(_value);

    /// <summary>
    /// Creates a failed <see cref="ErrorOr{T}"/> via <c>ErrorOrFactory.From</c>.
    /// </summary>
    [Benchmark]
    public void ErrorOr_Create_Failure()
        => _errorOrFailure = ErrorOrFactory.From<int>(ErrorOr.Error.NotFound(code: _code, description: _message));

    // ── CSharpFunctionalExtensions ────────────────────────────────────

    /// <summary>
    /// Creates a successful <see cref="CSharpFunctionalExtensions.Result{T}"/> via <c>Result.Success</c>.
    /// </summary>
    [Benchmark]
    public void CSharpFunctionalExtensions_Create_Success()
        => _cfeSuccess = CSharpFunctionalExtensions.Result.Success<int>(_value);

    /// <summary>
    /// Creates a failed <see cref="CSharpFunctionalExtensions.Result{T}"/> via <c>Result.Failure</c>.
    /// </summary>
    [Benchmark]
    public void CSharpFunctionalExtensions_Create_Failure()
        => _cfeFailure = CSharpFunctionalExtensions.Result.Failure<int>(_message);

    // ── ZeroResult ─────────────────────────────────────────────────────

    /// <summary>
    /// Creates a successful ZeroResult <c>Result&lt;int, SingleError&gt;</c> via the static factory.
    /// </summary>
    [Benchmark]
    public void ZeroResult_Create_Success()
        => _zeroSuccess = ZeroResult.Result.Success<int, SingleError>(_value);

    /// <summary>
    /// Creates a failed ZeroResult <c>Result&lt;int, SingleError&gt;</c> via the static factory.
    /// </summary>
    [Benchmark]
    public void ZeroResult_Create_Failure()
        => _zeroFailure = ZeroResult.Result.Failure<int, SingleError>(new SingleError(_message));
}
