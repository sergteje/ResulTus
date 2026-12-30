// Copyright (c) ResulTus. All rights reserved.

using System.Net;
using System.Text;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ResulTus;
using ResulTus.AspNetCore;
using ResulTus.Collections;
using ResulTus.Contracts;
using ResulTus.Contracts.Mediator;
using ResulTus.Diagnostics;
using ResulTus.Extensions;
using ResulTus.HttpClient;
using ResulTus.Logging;
using ResulTus.Mapper;
using ResulTus.Mediator;
using ResulTus.Resilience;
using ResulTus.Resilience.DependencyInjection;
using ResulTus.Serialization;
using ResulTus.Testing;
using ResulTus.Union;
using ResulTus.Validation;
using ResulTus.Validation.FluentValidation;
using ResulTus.Workflow;

// Core, extensions, collections and consumer assertion helpers.
var result = Result<int>.Success(21);
Check(result.Map(value => value * 2).ShouldSucceed() == 42, "Extensions / Testing");
Check(new[] { result, Result<int>.Success(1) }.Sequence().ShouldSucceed().Sum() == 22,
    "Collections");
Check(Result<int, string>.Failure("missing").ShouldFail() == "missing", "Core typed result");

// Reflection-based JSON is deliberate in this ordinary consumer; the independent AOT
// consumer runs the metadata-bound, source-generated serialization path.
var jsonOptions = new JsonSerializerOptions().AddResulTusConverters();
string json = JsonSerializer.Serialize(result, jsonOptions);
Check(JsonSerializer.Deserialize<Result<int>>(json, jsonOptions).ShouldSucceed() == 21,
    "Serialization");

// ASP.NET Core mapping without network/server, including failure code.
var endpoint = Result<string>.Failure(PackedErrors.Missing()).ToHttpResult();
Check(endpoint is IStatusCodeHttpResult { StatusCode: 404 }, "AspNetCore");

// Both built-in validation and FluentValidation adapter.
var issues = new ValidationErrors(new[] { new ValidationIssue("Name", "Name is required") });
Check(issues.HasErrors && issues.ToDictionary()["Name"].Length == 1, "Validation");
var invalid = new PackedCustomer { Name = "" }.Validate(new PackedCustomerValidator());
Check(invalid.ShouldFail().HasErrors, "Validation.FluentValidation");

// Logging and diagnostics work with consumer-supplied logger/delegate, no network/clock assertion.
Check(Result<int>.Failure(PackedErrors.Missing())
    .LogFailure(NullLogger.Instance, "Lookup").ShouldFail().Code == "MISSING", "Logging");
Func<Result<int>> operation = () => Result<int>.Success(42);
Check(operation.Measure("packed").Result.ShouldSucceed() == 42, "Diagnostics");

// HttpClient integration: a fake response avoids network and probes malformed ProblemDetails.
using var client = new System.Net.Http.HttpClient(new PackedHttpHandler());
using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.invalid/");
using var response = await client.SendAsync(request);
var httpError = (await response.ToResultAsync()).ShouldFail();
Check(httpError.Kind == HttpClientFailureKind.StatusError && httpError.Status == HttpStatusCode.Conflict,
    "HttpClient");

// Source-generated error factory, discriminated union, contract validator and mapping API.
Check(PackedErrors.InvalidName().Code == "INVALID_NAME", "SourceGenerators");
Check(Option<int>.Some(42).Match(value => value, () => 0) == 42, "Union");
var shape = PackedShape.FromSquare(new PackedShape.Square(7));
Check(shape.Match(circle => circle.Radius, square => square.Side) == 7, "Union.SourceGenerators");
Check(PackedFormValidator.Instance.Validate(new PackedForm { Name = "" }).IsFailure,
    "Contracts.SourceGenerators");
Check(new PackedMapper().ToDto(new PackedCustomer { Name = "Ada" }).Name == "Ada",
    "Mapper.SourceGenerators");
var variantMapper = new PackedUnionMapper();
Check(variantMapper.Map(new PackedUnionInput.Number(41)).Match(onLabel: _ => -1, onCount: count => count.Value) == 42
    && variantMapper.Map(new PackedUnionInput.Text("ok")).Match(onLabel: label => label.Value, onCount: _ => "") == "ok",
    "Mapper.SourceGenerators explicit union variants");
var packedFallible = new PackedFallibleMapper().Map(new PackedFallibleInput { Value = "42" });
Check(packedFallible.TryGetValue(out var packedValue, out _) && packedValue?.Value == 42,
    "Mapper.SourceGenerators fallible");
Check(new PackedFallibleMapper().Map(new PackedFallibleInput { Value = "bad" }).ShouldFail().Code == "INVALID_NUMBER",
    "Mapper.SourceGenerators fallible failure");

// Runtime mediator + generated registrations, Contracts integration and Resilience DI.
var services = new ServiceCollection()
    .AddContractResultValidation<PackedForm, string>(PackedFormValidator.Instance)
    .AddResulTusMediator()
    .AddResiliencePolicy(builder => builder.Retry(maxAttempts: 2, baseDelay: TimeSpan.FromMilliseconds(20)));
using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
Check((await mediator.Send(new PackedForm { Name = "Ada" })).ShouldSucceed() == "Ada",
    "Mediator / Mediator.SourceGenerators");
Check((await mediator.Send(new PackedForm { Name = "" })).IsFailure,
    "Contracts.Mediator / Contracts");

var policy = provider.GetRequiredService<ResiliencePolicy>();
Check((await policy.ExecuteAsync(_ => Task.FromResult(Result<int>.Success(42)))).ShouldSucceed() == 42,
    "Resilience / Resilience.DependencyInjection");

var workflow = WorkflowBuilder<int>.Create().Then(state => Result<int>.Success(state + 1)).Build();
Check((await workflow.ExecuteAsync(41)).ShouldSucceed() == 42, "Workflow");
Console.WriteLine("All packed runtime, integration and generated API checks passed.");

static void Check(bool success, string package)
{
    if (!success) throw new InvalidOperationException($"Packed consumer failed: {package}");
}

public sealed class PackedCustomer
{
    public string Name { get; set; } = "";
}

public sealed class PackedCustomerValidator : AbstractValidator<PackedCustomer>
{
    public PackedCustomerValidator() => RuleFor(customer => customer.Name).NotEmpty();
}

public sealed class PackedHttpHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("{\"title\":\"Conflict\",\"status\":409,\"extra\":1,\"extra\":2}",
                Encoding.UTF8, "application/problem+json"),
            RequestMessage = request,
        });
}

[ResultErrors]
public static partial class PackedErrors
{
    [ErrorFactory("INVALID_NAME", ErrorType.Validation, null)]
    public static partial Error InvalidName();

    [ErrorFactory("INVALID_NUMBER", ErrorType.Validation, null)]
    public static partial Error InvalidNumber();

    [ErrorFactory("MISSING", ErrorType.NotFound, null)]
    public static partial Error Missing();
}

[Union]
public partial record PackedShape
{
    public sealed record Circle(int Radius);
    public sealed record Square(int Side);
}

[Contract]
public sealed class PackedForm : IRequest<Result<string>>
{
    [ContractRequired]
    public string? Name { get; set; }
}

public sealed class PackedFormHandler : IRequestHandler<PackedForm, Result<string>>
{
    public ValueTask<Result<string>> Handle(PackedForm request, CancellationToken cancellationToken)
        => new(Result<string>.Success(request.Name ?? ""));
}

public sealed class PackedDto
{
    public string Name { get; set; } = "";
}

[Mapper]
public partial class PackedMapper
{
    public partial PackedDto ToDto(PackedCustomer source);
}

public sealed class PackedFallibleInput { public string Value { get; set; } = ""; }
public sealed class PackedFallibleOutput(int Value) { public int Value { get; } = Value; }
[Mapper]
public partial class PackedFallibleMapper
{
    [MapFallible]
    public partial Result<PackedFallibleOutput> Map(PackedFallibleInput input);

    [MapConverter]
    private static Result<int> Parse(string input) => int.TryParse(input, out var value)
        ? Result<int>.Success(value)
        : Result<int>.Failure(PackedErrors.InvalidNumber());
}

// Explicit variant converters: generated unions and the mapper are compiled together.
[Union]
internal partial record PackedUnionInput
{
    public sealed record Number(int Value);
    public sealed record Text(string Value);
}

[Union]
internal partial record PackedUnionOutput
{
    public sealed record Label(string Value);
    public sealed record Count(int Value);
}

[Mapper]
internal partial class PackedUnionMapper
{
    internal partial PackedUnionOutput Map(PackedUnionInput source);

    [MapConverter]
    private static PackedUnionOutput.Count ToCount(PackedUnionInput.Number source) => new(source.Value + 1);

    [MapConverter]
    private static PackedUnionOutput.Label ToLabel(PackedUnionInput.Text source) => new(source.Value);
}
