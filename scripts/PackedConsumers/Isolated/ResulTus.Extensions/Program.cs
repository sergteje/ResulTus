// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Extensions;

var doubled = Result<int>.Success(21).Map(value => value * 2);
if (!doubled.TryGetValue(out var value) || value != 42)
    throw new InvalidOperationException("Map failed.");


var denied = Error.Forbidden("DENIED");
var missing = Error.NotFound("EXPORT_NOT_FOUND");
var alternateError = Error.Timeout("SCOPED_TIMEOUT");
var alternateCalls = 0;
ValueTask<Result<int>> Recover(Error error, CancellationToken token)
{
    if (error.Code != missing.Code)
    {
        return ValueTask.FromResult(Result<int>.Failure(error));
    }

    token.ThrowIfCancellationRequested();
    alternateCalls++;
    return ValueTask.FromResult(Result<int>.Failure(alternateError));
}

var unchanged = await Task.FromResult(Result<int>.Failure(denied)).RecoverResultAsync(Recover);
if (unchanged.TryGetValue(out _, out var unchangedError) || unchangedError != denied || alternateCalls != 0)
    throw new InvalidOperationException("Ineligible recovery changed the failure.");

var recovered = await ValueTask.FromResult(Result<int>.Failure(missing)).RecoverResultAsync(Recover);
if (recovered.TryGetValue(out _, out var recoveredError) || recoveredError != alternateError || alternateCalls != 1)
    throw new InvalidOperationException("Recovery discarded the alternate failure.");


var saved = await doubled.BindAsync((number, token) =>
    ValueTask.FromResult(number == 42 ? Result.Success() : Result.Failure(Error.Validation("NUMBER"))));
if (!saved.IsSuccess)
    throw new InvalidOperationException("Direct unit bind failed.");
var missingRow = Error.NotFound("ROW_MISSING");
Result<string> required = Result<string?>.Success(null).RequireValue(() => missingRow);
if (required.TryGetValue(out _, out var missingError) || missingError != missingRow)
    throw new InvalidOperationException("Nullable narrowing failed.");
