// Copyright (c) ResulTus. All rights reserved.

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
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

// Use the framework's RequestDelegate overload rather than reflection-based handler binding.
var builder = WebApplication.CreateSlimBuilder();
builder.Services.AddResultHttpPolicy(new ResultHttpPolicy(codeStatuses: [new("SMOKE_HTTP", 418)]));
await using var app = builder.Build();
var convention = app.MapGet("/metadata", (RequestDelegate)(_ => Task.CompletedTask));
new RouteHandlerBuilder([convention])
    .ProducesResultErrors([("SMOKE_HTTP", ErrorType.NotFound), ("OTHER", ErrorType.NotFound)])
    .WithResultHttpPolicy(new ResultHttpPolicy(typeStatuses: [new(ErrorType.NotFound, 422)]));
var metadata = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
    .Single().Metadata.GetOrderedMetadata<ResultErrorResponseMetadata>();
if (metadata.Count != 1 || metadata[0].StatusCode != 422
    || !metadata[0].ErrorCodes.SequenceEqual(new[] { "OTHER", "SMOKE_HTTP" }))
    throw new InvalidOperationException("Native packed catalog metadata failed.");
Console.WriteLine("Native packed AspNetCore catalog metadata passed.");
