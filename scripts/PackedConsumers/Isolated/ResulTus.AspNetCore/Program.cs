// Copyright (c) ResulTus. All rights reserved.

using Microsoft.AspNetCore.Http;
using ResulTus;
using ResulTus.AspNetCore;

var endpoint = Result<string>.Failure(Error.NotFound("Missing")).ToHttpResult();
if (endpoint is not IStatusCodeHttpResult { StatusCode: 404 })
    throw new InvalidOperationException("HTTP result mapping failed.");
