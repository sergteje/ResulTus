// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Logging.Tests;

/// <summary>A typed error used by the typed-result logging tests.</summary>
internal sealed record TestError(string Code, string? Message)
{
    internal Error ToError() => Error.NotFound(Code, Message);
}
