// Copyright (c) ResulTus. All rights reserved.

// The AOT smoke check: publishes trimmed and Native AOT, runs natively, and
// proves the source-generated System.Text.Json round trip of Result<int>
// end to end. Exits non-zero when any assertion fails so CI fails with the
// process. Every serializer call goes through the AOT-safe surface from
// api-completion S7: ResultJsonConverter<T> with a JsonTypeInfo<T> from the
// app's source-generated context, never reflection-based Deserialize<T>.

using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ResulTus;
using ResulTus.Mediator;
using ResulTus.Serialization;

var successResult = Result<int>.Success(41);
var failureResult = Result<int>.Failure(Error.Failure("E1", "boom"));

if (successResult.GetValueOrDefault() != 41)
{
    Fail("GetValueOrDefault on success");
}

if (failureResult.GetValueOrDefault(99) != 99)
{
    Fail("GetValueOrDefault on failure");
}

var converter = new ResultJsonConverter<int>(SmokeJsonContext.Default.Int32);

var successJson = RoundTrip(converter, successResult);
const string ExpectedSuccess = """{"isSuccess":true,"value":41}""";
if (!string.Equals(successJson, ExpectedSuccess, StringComparison.Ordinal))
{
    Fail($"success round trip wrote '{successJson}'");
}

var failureJson = RoundTrip(converter, failureResult);
const string ExpectedFailure = """{"isSuccess":false,"error":{"code":"E1","message":"boom","type":"Failure"}}""";
if (!string.Equals(failureJson, ExpectedFailure, StringComparison.Ordinal))
{
    Fail($"failure round trip wrote '{failureJson}'");
}

var parsedFailure = ReadResult(converter, """{"isSuccess":false,"error":{"code":"E9","type":"NotFound"}}""");
if (parsedFailure.TryGetValue(out _, out var error)
    || error.Code != "E9"
    || error.Type != ErrorType.NotFound)
{
    Fail("a failure was not read as its wire representation");
}

if (successResult.Match(value => value * 2, _ => -1) != 82)
{
    Fail("Match did not transform the success payload");
}

// The full JsonSerializer route: a source-generated carrier whose reachable graph includes the
// closed generic result, with the ResulTus converter registered on the context's options. This is
// the same shape the serialization suite's SourceGeneratedCarrier test proves; here it runs
// under actual trimming and Native AOT. The bare options overload (Serialize<TValue>(value,
// options)) is deliberately absent: it carries RequiresUnreferencedCode/RequiresDynamicCode and
// is not the AOT-safe consumer route for a custom Result converter.
var carrierOptions = new JsonSerializerOptions();
carrierOptions.Converters.Add(converter);
var carrierContext = new SmokeJsonContext(carrierOptions);
var carrier = new ConsumerCarrier(1, successResult);

var carrierJson = JsonSerializer.Serialize(carrier, carrierContext.ConsumerCarrier);
if (!string.Equals(carrierJson, """{"Tag":1,"Result":{"isSuccess":true,"value":41}}""", StringComparison.Ordinal))
{
    Fail($"carrier JsonSerializer.Serialize wrote '{carrierJson}'");
}

var carrierBack = JsonSerializer.Deserialize(carrierJson, carrierContext.ConsumerCarrier);
if (carrierBack is null || carrierBack.Tag != 1 || carrierBack.Result != successResult)
{
    Fail("carrier JsonSerializer.Deserialize changed the payload");
}

// Lightweight mediator prototype: one request, one open generic behavior and one handler, with
// both the success and the failure path observed after trimming and Native AOT publish.
var mediator = new ResulTus.Mediator.Generated.GeneratedMediator();
var greeting = await mediator.Send(new Greet("dev"));
if (!greeting.TryGetValue(out var text) || text != "hello dev")
{
    Fail("mediator success path");
}

var refused = await mediator.Send(new Greet(string.Empty));
if (refused.IsSuccess
    || !refused.TryGetError(out var refusedError)
    || refusedError.Code != "EMPTY")
{
    Fail("mediator failure path");
}

if (GreetTrace.Calls != 2)
{
    Fail("mediator behavior pipeline did not run for both dispatches");
}

Console.WriteLine("aot-smoke: all assertions passed");
return 0;

// Sends the value through the converter's full write/read cycle and returns
// exactly what the write produced.
static string RoundTrip(ResultJsonConverter<int> converter, Result<int> value)
{
    using var stream = new MemoryStream();
    using (var writer = new Utf8JsonWriter(stream))
    {
        converter.Write(writer, value, new JsonSerializerOptions());
    }

    var json = Encoding.UTF8.GetString(stream.ToArray());
    var parsed = ReadResult(converter, json);
    if (parsed != value)
    {
        Fail($"round trip changed the payload: '{json}'");
    }

    return json;
}

static Result<int> ReadResult(ResultJsonConverter<int> converter, string json)
{
    var bytes = Encoding.UTF8.GetBytes(json);
    var reader = new Utf8JsonReader(bytes);
    if (!reader.Read())
    {
        Fail("empty JSON payload");
    }

    return converter.Read(ref reader, typeof(Result<int>), new JsonSerializerOptions());
}

static void Fail(string reason)
{
    Console.Error.WriteLine($"aot-smoke: {reason}");
    Environment.Exit(1);
}

[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(ConsumerCarrier))]
internal sealed partial class SmokeJsonContext : JsonSerializerContext;

/// <summary>A carrier payload making the closed generic result reachable for the context.</summary>
internal sealed record ConsumerCarrier(int Tag, Result<int> Result);

/// <summary>A request handled through the prototype mediator.</summary>
internal sealed record Greet(string Name) : IRequest<Result<string>>;

/// <summary>The single handler for <see cref="Greet"/>.</summary>
internal sealed class GreetHandler : IRequestHandler<Greet, Result<string>>
{
    public ValueTask<Result<string>> Handle(Greet request, CancellationToken cancellationToken)
        => new(request.Name.Length == 0
            ? Result<string>.Failure(Error.Failure("EMPTY", "name is empty"))
            : Result<string>.Success("hello " + request.Name));
}

/// <summary>One open generic behavior closed by the generator for every request.</summary>
internal sealed class GreetBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken)
    {
        GreetTrace.Calls++;
        return next(request, cancellationToken);
    }
}

/// <summary>Counts behavior invocations for the smoke assertions.</summary>
internal static class GreetTrace
{
    internal static int Calls;
}
