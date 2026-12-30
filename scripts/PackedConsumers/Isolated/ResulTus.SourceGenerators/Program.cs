// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.SourceGenerators;

if (Errors.Missing(42).Code != "MISSING" || Errors.Missing(42).Message != "Missing 42")
    throw new InvalidOperationException("Generated error factory failed.");

if (!Errors.ErrorCatalog.TryGet("MISSING", out var metadata)
    || metadata.Code != Errors.MissingCode || metadata.Type != ErrorType.NotFound
    || Errors.ErrorCatalog.Entries.Count != 1 || Errors.ErrorCatalog.TryGet("missing", out _)
    || Errors.ErrorCatalog.TryGet(null, out _))
    throw new InvalidOperationException("Generated error catalog failed.");

[ResultErrors, GenerateErrorCatalog]
public static partial class Errors
{
    [ErrorFactory("MISSING", ErrorType.NotFound, "Missing {id}")]
    public static partial Error Missing(int id);
}
