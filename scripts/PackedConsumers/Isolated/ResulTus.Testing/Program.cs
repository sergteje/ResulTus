// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Testing;

if (Result<int>.Success(42).ShouldSucceed() != 42)
    throw new InvalidOperationException("Assertion failed.");
