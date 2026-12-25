// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.Logging.Abstractions;
using ResulTus;
using ResulTus.Logging;

var result = Result<int>.Failure(Error.NotFound("Missing")).LogFailure(NullLogger.Instance, "Lookup");
if (result.IsSuccess)
    throw new InvalidOperationException("Logging changed the result.");
