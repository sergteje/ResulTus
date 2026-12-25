// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Collections;

var batch = new[] { Result<int>.Success(21), Result<int>.Success(21) }.Sequence();
if (!batch.TryGetValue(out var values) || values is null || values.Sum() != 42)
    throw new InvalidOperationException("Sequence failed.");
