// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Union.Tests;

/// <summary>Conversions between the union types and ResulTus <c>Result</c>/<c>Error</c>.</summary>
public class UnionResultExtensionsTests
{
    /// <summary>GIVEN an option WHEN converted with a fixed error THEN Some succeeds and None fails.</summary>
    [Fact]
    public void Option_ToResult_ShouldMapSomeAndNone()
    {
        var error = Error.NotFound("MISSING", "no value");

        var success = Option<int>.Some(5).ToResult(error);
        success.IsSuccess.Should().BeTrue();
        success.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(5);

        var failure = Option<int>.None.ToResult(error);
        failure.IsFailure.Should().BeTrue();
        failure.TryGetError(out var actual).Should().BeTrue();
        actual.Should().Be(error);
    }

    /// <summary>GIVEN an option WHEN converted with an error factory THEN the factory runs only for None.</summary>
    [Fact]
    public void Option_ToResult_WithFactory_ShouldBeLazy()
    {
        var calls = 0;

        Error Factory()
        {
            calls++;
            return Error.Failure("NONE");
        }

        Option<int>.Some(1).ToResult(Factory).IsSuccess.Should().BeTrue();
        calls.Should().Be(0);

        var failure = Option<int>.None.ToResult(Factory);
        failure.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("NONE");
        calls.Should().Be(1);
    }

    /// <summary>GIVEN an option WHEN the error factory is null THEN the call throws.</summary>
    [Fact]
    public void Option_ToResult_ShouldRejectNullErrorFactory()
        => FluentActions.Invoking(() => Option<int>.Some(1).ToResult(null!))
            .Should().Throw<ArgumentNullException>();

    /// <summary>GIVEN a result WHEN converted to an option THEN failure becomes None.</summary>
    [Fact]
    public void Result_ToOption_ShouldMapSuccessAndFailure()
    {
        Result<int>.Success(5).ToOption().Should().Be(Option<int>.Some(5));

        var failure = Result<int>.Failure(Error.Failure("E", "boom"));
        failure.ToOption().Should().Be(Option<int>.None);
    }

    /// <summary>GIVEN an either WHEN converted to a result THEN Right succeeds and Left maps to an error.</summary>
    [Fact]
    public void Either_ToResult_ShouldMapRightAndLeft()
    {
        var right = Either<int, string>.Right("ok").ToResult(left => Error.Failure("L" + left));
        right.IsSuccess.Should().BeTrue();
        right.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be("ok");

        var left = Either<int, string>.Left(3).ToResult(left => Error.Failure("L" + left));
        left.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("L3");
    }

    /// <summary>GIVEN an either WHEN the error mapper is null THEN the call throws.</summary>
    [Fact]
    public void Either_ToResult_ShouldRejectNullMapper()
        => FluentActions.Invoking(() => Either<int, string>.Right("ok").ToResult<int, string>(null!))
            .Should().Throw<ArgumentNullException>();

    /// <summary>GIVEN a result WHEN converted to an either THEN failure maps to Left.</summary>
    [Fact]
    public void Result_ToEither_ShouldMapSuccessAndFailure()
    {
        var success = Result<int>.Success(5).ToEither<string, int>(static error => error.Code);
        success.Should().Be(Either<string, int>.Right(5));

        var failure = Result<int>.Failure(Error.NotFound("NOPE")).ToEither<string, int>(static error => error.Code);
        failure.Should().Be(Either<string, int>.Left("NOPE"));
    }

    /// <summary>GIVEN a result WHEN the error mapper is null THEN the call throws.</summary>
    [Fact]
    public void Result_ToEither_ShouldRejectNullMapper()
        => FluentActions.Invoking(() => Result<int>.Success(1).ToEither<string, int>(null!))
            .Should().Throw<ArgumentNullException>();

    /// <summary>GIVEN an either WHEN converted to an option THEN only Right survives as Some.</summary>
    [Fact]
    public void Either_ToOption_ShouldKeepRightAndDropLeft()
    {
        Either<string, int>.Right(5).ToOption().Should().Be(Option<int>.Some(5));
        Either<string, int>.Left("bad").ToOption().Should().Be(Option<int>.None);
    }

    /// <summary>GIVEN an option WHEN converted to an either THEN None becomes the supplied left.</summary>
    [Fact]
    public void Option_ToEither_ShouldMapSomeAndNone()
    {
        Option<int>.Some(5).ToEither<string, int>("missing").Should().Be(Either<string, int>.Right(5));
        Option<int>.None.ToEither<string, int>("missing").Should().Be(Either<string, int>.Left("missing"));

        var calls = 0;
        string Factory()
        {
            calls++;
            return "lazy";
        }

        Option<int>.Some(1).ToEither<string, int>(Factory).Should().Be(Either<string, int>.Right(1));
        calls.Should().Be(0);
        Option<int>.None.ToEither<string, int>(Factory).Should().Be(Either<string, int>.Left("lazy"));
        calls.Should().Be(1);

        FluentActions.Invoking(() => Option<int>.None.ToEither<string, int>((Func<string>)null!))
            .Should().Throw<ArgumentNullException>();
    }
}
