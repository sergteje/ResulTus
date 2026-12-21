// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks;

namespace ResulTus.Resilience.Tests;

/// <summary>Test-only wrappers that supply the xUnit test cancellation token.</summary>
internal static class ResilienceTestExtensions
{
    internal static ValueTask<Result<T>> RunAsync<T>(
        this ResiliencePolicy policy,
        Func<CancellationToken, Task<Result<T>>> operation)
        => policy.ExecuteAsync(operation, TestContext.Current.CancellationToken);

    internal static ValueTask<Result> RunAsync(
        this ResiliencePolicy policy,
        Func<CancellationToken, Task<Result>> operation)
        => policy.ExecuteAsync(operation, TestContext.Current.CancellationToken);

    internal static ValueTask<Result<TSuccess, TError>> RunAsync<TSuccess, TError>(
        this ResiliencePolicy policy,
        Func<CancellationToken, Task<Result<TSuccess, TError>>> operation,
        Func<Error, TError> policyErrorFactory,
        Func<TError, bool>? isRetryable = null)
        => policy.ExecuteAsync(operation, policyErrorFactory, isRetryable, TestContext.Current.CancellationToken);
}
