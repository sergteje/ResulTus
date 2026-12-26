// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Extensions.Tests;

/// <summary>Exercises direct asynchronous binds and explicit nullable-success narrowing.</summary>
public sealed class DirectAsyncCompositionTests
{
    private static readonly Error Original = Error.Forbidden("DENIED");
    private static readonly Error Alternate = Error.Timeout("TIMEOUT");

    /// <summary>All four direct input/output shapes preserve the operation's result.</summary>
    [Fact]
    public async Task GivenSuccessfulSources_WhenBinding_ThenAllResultShapesRetainAlternateOutcome()
    {
        using var source = new CancellationTokenSource();
        var value = Result<int>.Success(7);
        var unit = Result.Success();
        var result1 = await value.BindAsync(async (number, token) =>
        {
            await Task.Yield();
            token.Should().Be(source.Token);
            return Result<string>.Success(number.ToString());
        }, source.Token);
        result1.Should().Be(Result<string>.Success("7"));
        (await value.BindAsync((_, _) => ValueTask.FromResult(Result.Failure(Alternate)))).Should().Be(Result.Failure(Alternate));
        (await unit.BindAsync(_ => ValueTask.FromResult(Result<int>.Failure(Alternate)))).Should().Be(Result<int>.Failure(Alternate));
        (await unit.BindAsync(_ => ValueTask.FromResult(Result.Success()))).Should().Be(Result.Success());
    }

    /// <summary>A failure skips every direct binder and retains the original error.</summary>
    [Fact]
    public async Task GivenFailedSources_WhenBinding_ThenNoDelegateRuns()
    {
        var calls = 0;
        ValueTask<Result> ToUnit() { calls++; return ValueTask.FromResult(Result.Success()); }
        ValueTask<Result<int>> ToValue() { calls++; return ValueTask.FromResult(Result<int>.Success(2)); }
        var value = Result<int>.Failure(Original);
        var unit = Result.Failure(Original);
        (await value.BindAsync((_, _) => ToValue())).Should().Be(Result<int>.Failure(Original));
        (await value.BindAsync((_, _) => ToUnit())).Should().Be(Result.Failure(Original));
        (await unit.BindAsync(_ => ToValue())).Should().Be(Result<int>.Failure(Original));
        (await unit.BindAsync(_ => ToUnit())).Should().Be(Result.Failure(Original));
        calls.Should().Be(0);
    }

    /// <summary>As with the async-receiver overloads, pre-cancellation precedes even a failed source.</summary>
    [Fact]
    public async Task GivenCancelledToken_WhenBindingFailedSources_ThenCancellationWins()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var value = Result<int>.Failure(Original);
        var unit = Result.Failure(Original);
        Func<Task>[] calls =
        [
            () => value.BindAsync((_, _) => ValueTask.FromResult(Result<int>.Success(2)), source.Token).AsTask(),
            () => value.BindAsync((_, _) => ValueTask.FromResult(Result.Success()), source.Token).AsTask(),
            () => unit.BindAsync(_ => ValueTask.FromResult(Result<int>.Success(2)), source.Token).AsTask(),
            () => unit.BindAsync(_ => ValueTask.FromResult(Result.Success()), source.Token).AsTask(),
        ];
        foreach (var call in calls)
        {
            (await call.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        }
    }

    /// <summary>Null callbacks and thrown exceptions propagate on the direct overloads.</summary>
    [Fact]
    public async Task GivenBadCallback_WhenBinding_ThenExceptionPropagates()
    {
        var value = Result<int>.Success(7);
        var unit = Result.Success();
        Func<Task>[] nulls =
        [
            () => value.BindAsync<int, string>(null!).AsTask(),
            () => value.BindAsync<int>(null!).AsTask(),
            () => unit.BindAsync<string>(null!).AsTask(),
            () => unit.BindAsync(null!).AsTask(),
        ];
        foreach (var call in nulls)
        {
            await call.Should().ThrowAsync<ArgumentNullException>();
        }

        var error = new InvalidOperationException("binder");
        Func<Task> throwing = () => unit.BindAsync(_ => throw error).AsTask();
        (await throwing.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(error);
    }

    /// <summary>RequireValue narrows reference-type success and invokes its factory only for successful null.</summary>
    [Fact]
    public void GivenNullableSuccess_WhenRequired_ThenNullAloneUsesErrorFactory()
    {
        var calls = 0;
        Error Factory() { calls++; return Alternate; }
        Result<string> nonNull = Result<string?>.Success("row").RequireValue(Factory);
        nonNull.Should().Be(Result<string>.Success("row"));
        Result<string> failed = Result<string?>.Failure(Original).RequireValue(Factory);
        failed.Should().Be(Result<string>.Failure(Original));
        calls.Should().Be(0);
        Result<string> missing = Result<string?>.Success(null).RequireValue(Factory);
        missing.Should().Be(Result<string>.Failure(Alternate));
        calls.Should().Be(1);

        // A nullable success remains valid until narrowed explicitly.
        Result<string?>.Success(null).IsSuccess.Should().BeTrue();
        Action guard = () => Result<string?>.Success("row").RequireValue(null!);
        guard.Should().Throw<ArgumentNullException>();
    }
}
