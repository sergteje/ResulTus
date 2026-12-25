// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Extensions;

var doubled = Result<int>.Success(21).Map(value => value * 2);
if (!doubled.TryGetValue(out var value) || value != 42)
    throw new InvalidOperationException("Map failed.");
