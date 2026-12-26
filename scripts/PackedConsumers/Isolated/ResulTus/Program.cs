// Copyright (c) ResulTus. All rights reserved.

using ResulTus;

var result = Result<int>.Success(42);
if (!result.TryGetValue(out var value) || value != 42 || Result<int, string>.Failure("no").IsSuccess)
    throw new InvalidOperationException("Core result failed.");


var denied = Error.Forbidden("DENIED");
var mapped = false;
Error Map(Exception _) { mapped = true; return Error.Unexpected("MAPPED"); }
var captured = await Result.TryResultAsync(_ => Task.FromResult(Result<int>.Failure(denied)), Map);
if (captured.TryGetValue(out _, out var capturedError) || capturedError != denied || mapped)
    throw new InvalidOperationException("Flat capture changed a returned failure.");
var unitCaptured = await Result.TryResultValueTaskAsync(_ => ValueTask.FromResult(Result.Success()), Map);
if (!unitCaptured.IsSuccess || mapped)
    throw new InvalidOperationException("Flat unit capture failed.");
var capturedException = await Result.TryResultAsync<int>(
    _ => Task.FromException<Result<int>>(new InvalidOperationException("operation")), Map);
if (capturedException.TryGetValue(out _, out var mappedError) || mappedError.Code != "MAPPED" || !mapped)
    throw new InvalidOperationException("Flat capture did not classify an exception.");
