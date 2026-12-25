// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Diagnostics;

Func<Result<int>> operation = () => Result<int>.Success(42);
if (!operation.Measure("isolated").Result.TryGetValue(out var value) || value != 42)
    throw new InvalidOperationException("Measured outcome failed.");
