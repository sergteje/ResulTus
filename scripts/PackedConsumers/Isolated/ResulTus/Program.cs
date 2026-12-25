// Copyright (c) ResulTus. All rights reserved.

using ResulTus;

var result = Result<int>.Success(42);
if (!result.TryGetValue(out var value) || value != 42 || Result<int, string>.Failure("no").IsSuccess)
    throw new InvalidOperationException("Core result failed.");
