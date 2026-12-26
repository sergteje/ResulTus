// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Extensions.Tests;

/// <summary>Contract tests for the synchronous typed combinator and query syntax.</summary>
public class QueryCompositionTests
{
    /// <summary>
    /// GIVEN two independent typed results
    /// WHEN combined with a selector
    /// THEN only the success pair is projected; otherwise the first error wins.
    /// </summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Combine_WithSelector_ShouldKeepFirstFailure(bool firstSucceeds, bool secondSucceeds)
    {
        var first = firstSucceeds ? Result<int, string>.Success(7) : Result<int, string>.Failure("first");
        var second = secondSucceeds ? Result<string, string>.Success("abc") : Result<string, string>.Failure("second");
        var calls = 0;

        Result<int, string> combined = first.Combine(second, (number, word) =>
        {
            calls++;
            return number + word.Length;
        });

        if (firstSucceeds && secondSucceeds)
        {
            combined.TryGetValue(out var value).Should().BeTrue();
            value.Should().Be(10);
            calls.Should().Be(1);
        }
        else
        {
            combined.TryGetError(out var error).Should().BeTrue();
            error.Should().Be(firstSucceeds ? "second" : "first");
            calls.Should().Be(0);
        }
    }

    /// <summary>
    /// GIVEN typed results with null and default payloads
    /// WHEN combined
    /// THEN the tuple keeps argument order and an absent error is still a failure.
    /// </summary>
    [Fact]
    public void Combine_ShouldKeepTupleNamesAndNullPayloads()
    {
        Result<(string? First, int Second), string?> pair =
            Result<string?, string?>.Success(null).Combine(Result<int, string?>.Success(2));

        pair.TryGetValue(out var tuple).Should().BeTrue();
        tuple.First.Should().BeNull();
        tuple.Second.Should().Be(2);

        var firstFailure = default(Result<int, string?>).Combine(Result<int, string?>.Failure("later"));
        firstFailure.TryGetError(out var firstError).Should().BeTrue();
        firstError.Should().BeNull();

        var secondFailure = Result<int, string?>.Success(1).Combine(Result<int, string?>.Failure(null));
        secondFailure.TryGetError(out var secondError).Should().BeTrue();
        secondError.Should().BeNull();

        var projectedFailure = default(Result<int, string?>).Combine(
            Result<int, string?>.Failure("later"), static (a, b) => a + b);
        projectedFailure.TryGetError(out var projectedError).Should().BeTrue();
        projectedError.Should().BeNull();
    }

    /// <summary>
    /// GIVEN a typed result and a null selector
    /// WHEN Combine is called
    /// THEN argument validation is independent of the receiver's outcome.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Combine_ShouldRejectNullSelector(bool success)
    {
        var first = success ? Result<int, string>.Success(1) : Result<int, string>.Failure("first");
        var second = Result<int, string>.Success(2);
        Func<int, int, int> selector = null!;

        Action action = () => first.Combine(second, selector);
        Assert.Throws<ArgumentNullException>(action).ParamName.Should().Be("selector");
    }

    /// <summary>
    /// GIVEN value results and typed results with two or three from clauses
    /// WHEN written using C# query syntax
    /// THEN the projected value and the error tier are preserved.
    /// </summary>
    [Fact]
    public void QuerySyntax_ShouldComposeBothValueBearingTiers()
    {
        Result<int> value =
            from first in Result<int>.Success(2)
            from second in Result<int>.Success(first + 3)
            from third in Result<int>.Success(first + second)
            select first + second + third;
        value.GetValueOrDefault().Should().Be(14);

        Result<int, string> typed =
            from first in Result<int, string>.Success(2)
            from second in Result<int, string>.Success(first + 3)
            select first * second;
        typed.TryGetValue(out var typedValue).Should().BeTrue();
        typedValue.Should().Be(10);

        Result<int, string> expanded =
            from first in Result<int, string>.Success(2)
            from second in Result<int, string>.Success(first + 3)
            from third in Result<int, string>.Success(first + second)
            select first + second + third;
        expanded.TryGetValue(out var expandedValue).Should().BeTrue();
        expandedValue.Should().Be(14);

        // These use Select rather than the compiler's SelectMany translation.
        Result<int> selected = from n in Result<int>.Success(2) select n * 3;
        Result<int, string> typedSelected = from n in Result<int, string>.Success(2) select n * 3;
        selected.GetValueOrDefault().Should().Be(6);
        typedSelected.TryGetValue(out var mapped).Should().BeTrue();
        mapped.Should().Be(6);
    }

    /// <summary>
    /// GIVEN the typed query's first or second step is a failure
    /// WHEN SelectMany is called
    /// THEN subsequent callbacks are skipped and the error remains unchanged.
    /// </summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TypedSelectMany_ShouldOnlyRunApplicableCallbacks(bool firstSucceeds, bool secondSucceeds)
    {
        var first = firstSucceeds ? Result<int, string?>.Success(7) : Result<int, string?>.Failure(null);
        var bindCalls = 0;
        var projectionCalls = 0;

        Result<int, string?> result = first.SelectMany(
            value =>
            {
                bindCalls++;
                return secondSucceeds ? Result<int, string?>.Success(value + 1) : Result<int, string?>.Failure("second");
            },
            (firstValue, secondValue) =>
            {
                projectionCalls++;
                return firstValue + secondValue;
            });

        bindCalls.Should().Be(firstSucceeds ? 1 : 0);
        projectionCalls.Should().Be(firstSucceeds && secondSucceeds ? 1 : 0);
        if (firstSucceeds && secondSucceeds)
        {
            result.TryGetValue(out var value).Should().BeTrue();
            value.Should().Be(15);
        }
        else
        {
            result.TryGetError(out var error).Should().BeTrue();
            error.Should().Be(firstSucceeds ? "second" : null);
        }
    }

    /// <summary>
    /// GIVEN the value query's first or second step is a failure
    /// WHEN SelectMany is called
    /// THEN subsequent callbacks are skipped and the error remains unchanged.
    /// </summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ValueSelectMany_ShouldOnlyRunApplicableCallbacks(bool firstSucceeds, bool secondSucceeds)
    {
        var firstError = Error.Conflict("first");
        var secondError = Error.NotFound("second");
        var first = firstSucceeds ? Result<int>.Success(7) : Result<int>.Failure(firstError);
        var bindCalls = 0;
        var projectionCalls = 0;

        Result<int> result = first.SelectMany(
            value =>
            {
                bindCalls++;
                return secondSucceeds ? Result<int>.Success(value + 1) : Result<int>.Failure(secondError);
            },
            (firstValue, secondValue) =>
            {
                projectionCalls++;
                return firstValue + secondValue;
            });

        bindCalls.Should().Be(firstSucceeds ? 1 : 0);
        projectionCalls.Should().Be(firstSucceeds && secondSucceeds ? 1 : 0);
        if (firstSucceeds && secondSucceeds)
        {
            result.GetValueOrDefault().Should().Be(15);
        }
        else
        {
            result.TryGetError(out var error).Should().BeTrue();
            error.Should().Be(firstSucceeds ? secondError : firstError);
        }
    }

    /// <summary>
    /// GIVEN a failed step within a three-from query
    /// WHEN evaluated
    /// THEN the trailing operation and final selector never run.
    /// </summary>
    [Fact]
    public void QuerySyntax_ShouldShortCircuitTheThirdStepAndProjection()
    {
        var calls = 0;
        Result<int, string> Tail(int value)
        {
            calls++;
            return Result<int, string>.Success(value);
        }

        int Project(int value)
        {
            calls++;
            return value;
        }

        Result<int, string> result =
            from first in Result<int, string>.Success(1)
            from second in Result<int, string>.Failure("stop")
            from third in Tail(first + second)
            select Project(third);
        result.TryGetError(out var error).Should().BeTrue();
        error.Should().Be("stop");
        calls.Should().Be(0);
    }

    /// <summary>
    /// GIVEN a failed input to Select and null callbacks to SelectMany
    /// WHEN invoked
    /// THEN Select stays short-circuited and invalid arguments still throw.
    /// </summary>
    [Fact]
    public void QueryOperators_ShouldGuardArgumentsAndSkipMapOnFailure()
    {
        var typed = Result<int, string>.Failure("stop");
        var value = Result<int>.Failure(Error.Validation("stop"));
        var calls = 0;
        int Map(int n)
        {
            calls++;
            return n;
        }

        typed.Select(Map).IsFailure.Should().BeTrue();
        value.Select(Map).IsFailure.Should().BeTrue();
        calls.Should().Be(0);

        Func<int, Result<int, string>> typedNext = static n => Result<int, string>.Success(n);
        Func<int, Result<int>> valueNext = static n => Result<int>.Success(n);
        Func<int, int, int> project = static (a, b) => a + b;
        Action[] guards =
        [
            () => typed.Select((Func<int, int>)null!),
            () => value.Select((Func<int, int>)null!),
            () => typed.SelectMany((Func<int, Result<int, string>>)null!, project),
            () => value.SelectMany((Func<int, Result<int>>)null!, project),
            () => typed.SelectMany(typedNext, (Func<int, int, int>)null!),
            () => value.SelectMany(valueNext, (Func<int, int, int>)null!),
        ];
        foreach (var guard in guards)
        {
            guard.Should().Throw<ArgumentNullException>();
        }
    }

    /// <summary>
    /// GIVEN callbacks that throw cancellation or unexpected exceptions
    /// WHEN invoked by a synchronous operator
    /// THEN exceptions propagate instead of being converted into result failures.
    /// </summary>
    [Fact]
    public void QueryOperators_ShouldNotConvertCallbackExceptions()
    {
        var typed = Result<int, string>.Success(1);
        var value = Result<int>.Success(1);
        Func<int, int, int> cancel = static (_, _) => throw new OperationCanceledException();
        Func<int, int, int> fault = static (_, _) => throw new InvalidOperationException("fault");

        Action combine = () => typed.Combine(typed, cancel);
        Action typedQuery = () => typed.SelectMany(static n => Result<int, string>.Success(n), fault);
        Action valueQuery = () => value.SelectMany(static n => Result<int>.Success(n), cancel);

        combine.Should().Throw<OperationCanceledException>();
        typedQuery.Should().Throw<InvalidOperationException>().WithMessage("fault");
        valueQuery.Should().Throw<OperationCanceledException>();
    }

    /// <summary>
    /// GIVEN LINQ and the fluent extension namespace are both in scope
    /// WHEN querying sequences and composing results
    /// THEN extension resolution does not change the existing collection or result operations.
    /// </summary>
    [Fact]
    public void QueryOperators_ShouldNotInterfereWithOtherExtensionMethods()
    {
        var sequence = from n in new[] { 1, 2 } from m in new[] { 3, 4 } select n + m;
        sequence.Should().Equal(4, 5, 5, 6);
        Result<(int First, int Second)> combined = Result<int>.Success(1).Combine(Result<int>.Success(2));
        combined.GetValueOrDefault().Second.Should().Be(2);
        Result<int> unitMapped = Result.Success().Map(static () => 3);
        unitMapped.GetValueOrDefault().Should().Be(3);
        var value = Result<int>.Success(2).Bind(static n => Result<int>.Success(n * 2));
        value.GetValueOrDefault().Should().Be(4);
    }

    private static Result<int, string?> _sink;

    /// <summary>
    /// GIVEN cached noncapturing selectors
    /// WHEN both paths of the typed combining operator are measured
    /// THEN no heap allocation is introduced by the operator itself.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Combine_ShouldNotAllocate(int failedArgument)
    {
        var first = failedArgument == 1 ? Result<int, string?>.Failure(null) : Result<int, string?>.Success(2);
        var second = failedArgument == 2 ? Result<int, string?>.Failure("error") : Result<int, string?>.Success(3);
        Func<int, int, int> selector = static (a, b) => a + b;

        var allocated = AllocationProbe.Measure(() =>
        {
            _sink = first.Combine(second, selector);
            return 0;
        }, warmups: 10_000, iterations: 10_000);

        GC.KeepAlive(_sink);
        allocated.Should().Be(0);
    }
}
