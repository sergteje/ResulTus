// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Testing;

if (Result<int>.Success(42).ShouldSucceed() != 42)
    throw new InvalidOperationException("Assertion failed.");

IReadOnlyList<Result<int, string>> rows = new[] { Result<int, string>.Failure("IMPORT_INVALID") };
if (rows.ShouldFailAt(0) != "IMPORT_INVALID")
    throw new InvalidOperationException("Indexed assertion failed.");
