// Copyright (c) ResulTus. All rights reserved.

using ResulTus;

if (Errors.Missing(42).Code != "MISSING" || Errors.Missing(42).Message != "Missing 42")
    throw new InvalidOperationException("Generated error factory failed.");

[ResultErrors]
public static partial class Errors
{
    [ErrorFactory("MISSING", ErrorType.NotFound, "Missing {id}")]
    public static partial Error Missing(int id);
}
