// Copyright (c) ResulTus. All rights reserved.

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.AspNetCore;

// This fixture is independent of the existing console AOT sample and references only the
// candidate AspNetCore package and ASP.NET Core framework. No socket or JSON serializer is used.
using var provider = new ServiceCollection()
    .AddResultHttpPolicy(new ResultHttpPolicy(codeStatuses: [new("SMOKE_HTTP", 418)]))
    .BuildServiceProvider();
var request = new DefaultHttpContext { RequestServices = provider };
var filter = new ResultEndpointFilter();
var invocation = new DefaultEndpointFilterInvocationContext(request, []);
var failure = Result.Failure(Error.NotFound("SMOKE_HTTP"));

if (await filter.InvokeAsync(invocation, _ => ValueTask.FromResult<object?>(failure))
    is not IStatusCodeHttpResult { StatusCode: 418 })
{
    throw new InvalidOperationException("Native global HTTP mapping failed.");
}

request.SetEndpoint(new Endpoint(null,
    new EndpointMetadataCollection(new ResultHttpPolicy(typeStatuses: [new(ErrorType.NotFound, 422)])),
    "HTTP mapping smoke"));

if (await filter.InvokeAsync(invocation, _ => ValueTask.FromResult<object?>(failure))
    is not IStatusCodeHttpResult { StatusCode: 422 })
{
    throw new InvalidOperationException("Native endpoint HTTP mapping failed.");
}

Console.WriteLine("Native packed AspNetCore contextual mapping passed.");
