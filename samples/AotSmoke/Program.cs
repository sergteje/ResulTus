// Copyright (c) ResulTus. All rights reserved.

// The AOT smoke check: publishes trimmed and Native AOT, runs natively, and
// proves the source-generated System.Text.Json round trip of Result<int>
// end to end. Exits non-zero when any assertion fails so CI fails with the
// process. Every serializer call goes through the AOT-safe surface from
// api-completion S7: ResultJsonConverter<T> with a JsonTypeInfo<T> from the
// app's source-generated context, never reflection-based Deserialize<T>.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Collections;
using ResulTus.Contracts;
using ResulTus.Contracts.Mediator;
using ResulTus.Mapper;
using ResulTus.Mediator;
using ResulTus.Resilience;
using ResulTus.Resilience.DependencyInjection;
using ResulTus.Serialization;
using ResulTus.Union;
using ResulTus.Union.Serialization;
using ResulTus.Workflow;
using ResulTus.Validation;

[assembly: MediatorModuleSelection(typeof(SmokeExcludedMediatorModule), false)]

var compositeValidator = new CompositeContractValidator<int>(
[
    (value, token) => ValueTask.FromResult(Result<int, ValidationErrors>.Success(value)),
]);
if (!(await compositeValidator.ValidateAsync(41, CancellationToken.None)).IsSuccess)
{
    Fail("composite validation");
}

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

var converter = new ResultJsonConverter<int>(SmokeJsonContext.Default.Int32, strictValidation: true);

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

// The strict envelope reader must reject contradictions and duplicates using metadata only.
AssertRejectedEnvelope(converter, """{"isSuccess":true,"value":41,"value":42}""");
AssertRejectedEnvelope(new UnitResultJsonConverter(strictValidation: true), """{"isSuccess":true,"value":null}""");
AssertRejectedEnvelope(
    new ResultJsonConverter<int, string>(SmokeJsonContext.Default.Int32, SmokeJsonContext.Default.String, strictValidation: true),
    """{"isSuccess":true,"value":41,"error":"conflict"}""");
try
{
    _ = JsonSerializer.Deserialize(
        """{"Tag":1,"Result":{"isSuccess":true,"value":41,"unknown":0}}""", carrierContext.ConsumerCarrier);
    Fail("strict source-generated carrier accepted an unknown member");
}
catch (JsonException)
{
    // Expected: the registered strict converter rejected the envelope.
}

// Mediator packages: one request, one open generic behavior and one handler, resolved from a
// real ServiceCollection container, with both the success and the failure path observed after
// trimming and Native AOT publish.
var services = new ServiceCollection();
services.AddContractResultValidation<SmokeValidatedRequest, string>(SmokeValidatedRequestValidator.Instance);
services.AddResiliencePolicy("smoke", builder => builder
    .Retry(maxAttempts: 2, baseDelay: TimeSpan.FromMilliseconds(1), maxDelay: TimeSpan.FromMilliseconds(2)));
var namedResilienceInvalid = services.TryAddNamedResiliencePolicies(new Dictionary<string, ResilienceOptions>
{
    ["batch-invalid-survivor"] = new(),
    ["batch-invalid"] = new() { CircuitBreakerFailureThreshold = 2 },
});
if (!namedResilienceInvalid.TryGetError(out var namedResilienceIssues)
    || namedResilienceIssues is null || namedResilienceIssues.Count != 1
    || namedResilienceIssues[0] != new ResiliencePolicyConfigurationIssue("batch-invalid", nameof(ResilienceOptions.CircuitBreakerOpenDuration)))
{
    Fail("named resilience batch invalid result");
}

var namedResilienceValid = services.TryAddNamedResiliencePolicies(new Dictionary<string, ResilienceOptions>
{
    ["batch-valid"] = new() { RetryMaxAttempts = 2 },
});
if (!namedResilienceValid.TryGetValue(out var namedResilienceServices) || !ReferenceEquals(services, namedResilienceServices))
{
    Fail("named resilience batch valid result");
}

services.AddResulTusMediator();
using var provider = services.BuildServiceProvider();
var namedResiliencePolicy = provider.GetRequiredKeyedService<ResiliencePolicy>("batch-valid");
if (provider.GetKeyedService<ResiliencePolicy>("batch-invalid-survivor") is not null
    || !ReferenceEquals(namedResiliencePolicy, provider.GetRequiredKeyedService<ResiliencePolicy>("batch-valid")))
{
    Fail("named resilience batch service resolution");
}

using var scope = provider.CreateScope();
var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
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

// Streaming pipeline: observe an element transformation and upstream disposal in the native build.
var streamMediator = scope.ServiceProvider.GetRequiredService<IStreamMediator>();
var streamValues = 0;
await foreach (var value in streamMediator.CreateStream(new SmokeNumbers()))
{
    streamValues++;
    if (value != 42)
    {
        Fail("stream pipeline did not transform the first element");
    }

    break;
}

if (streamValues != 1 || !SmokeNumbersHandler.Disposed)
{
    Fail("stream pipeline did not dispose upstream on early exit");
}

// Opt-in sequential collect publication observes faults and continues with later subscribers.
var collectingPublisher = scope.ServiceProvider.GetRequiredService<ICollectingNotificationPublisher>();
try
{
    await collectingPublisher.PublishCollecting(new SmokeNotification());
    Fail("collecting notification did not aggregate the failure");
}
catch (AggregateException failure)
{
    if (failure.InnerExceptions.Count != 1
        || failure.InnerExceptions[0].Message != "first"
        || !SmokeNotificationSuccess.Called)
    {
        Fail("collecting notification did not preserve the failure and later dispatch");
    }
}

// Union types: Option/Either/Union boundary conversions plus the AOT-safe converter route with
// JsonTypeInfo metadata from the source-generated context.
var unionJsonOptions = new JsonSerializerOptions();

var optionSomeJson = RoundTripUnionJson(
    new OptionJsonConverter<int>(SmokeJsonContext.Default.Int32, UnionJsonReadOptions.Strict),
    Option<int>.Some(42),
    unionJsonOptions);
if (!string.Equals(optionSomeJson, """{"isSome":true,"value":42}""", StringComparison.Ordinal))
{
    Fail($"option some wrote '{optionSomeJson}'");
}

var optionNoneJson = RoundTripUnionJson(
    new OptionJsonConverter<int>(SmokeJsonContext.Default.Int32),
    Option<int>.None,
    unionJsonOptions);
if (!string.Equals(optionNoneJson, """{"isSome":false}""", StringComparison.Ordinal))
{
    Fail($"option none wrote '{optionNoneJson}'");
}

var eitherLeftJson = RoundTripUnionJson(
    new EitherJsonConverter<int, string>(SmokeJsonContext.Default.Int32, SmokeJsonContext.Default.String, UnionJsonReadOptions.Strict),
    Either<int, string>.Left(7),
    unionJsonOptions);
if (!string.Equals(eitherLeftJson, """{"isLeft":true,"left":7}""", StringComparison.Ordinal))
{
    Fail($"either left wrote '{eitherLeftJson}'");
}

var eitherRightJson = RoundTripUnionJson(
    new EitherJsonConverter<int, string>(SmokeJsonContext.Default.Int32, SmokeJsonContext.Default.String),
    Either<int, string>.Right("ok"),
    unionJsonOptions);
if (!string.Equals(eitherRightJson, """{"isLeft":false,"right":"ok"}""", StringComparison.Ordinal))
{
    Fail($"either right wrote '{eitherRightJson}'");
}

var unionFirstJson = RoundTripUnionJson(
    new UnionJsonConverter<int, string>(SmokeJsonContext.Default.Int32, SmokeJsonContext.Default.String, UnionJsonReadOptions.Strict),
    Union<int, string>.First(3),
    unionJsonOptions);
if (!string.Equals(unionFirstJson, """{"isFirst":true,"first":3}""", StringComparison.Ordinal))
{
    Fail($"union first wrote '{unionFirstJson}'");
}

var unionSecondJson = RoundTripUnionJson(
    new UnionJsonConverter<int, string>(SmokeJsonContext.Default.Int32, SmokeJsonContext.Default.String),
    Union<int, string>.Second("ok"),
    unionJsonOptions);
if (!string.Equals(unionSecondJson, """{"isFirst":false,"second":"ok"}""", StringComparison.Ordinal))
{
    Fail($"union second wrote '{unionSecondJson}'");
}

ExpectUnionJsonRejection(new OptionJsonConverter<int>(SmokeJsonContext.Default.Int32, UnionJsonReadOptions.Strict),
    """{"isSome":false,"value":42}""", unionJsonOptions);
ExpectUnionJsonRejection(new EitherJsonConverter<int, string>(SmokeJsonContext.Default.Int32,
    SmokeJsonContext.Default.String, UnionJsonReadOptions.Strict),
    """{"isLeft":true,"left":1,"left":2}""", unionJsonOptions);
ExpectUnionJsonRejection(new UnionJsonConverter<int, string>(SmokeJsonContext.Default.Int32,
    SmokeJsonContext.Default.String, UnionJsonReadOptions.Strict | UnionJsonReadOptions.RejectUnknownMembers),
    """{"isFirst":false,"second":"ok","extra":0}""", unionJsonOptions);

var optionFailure = Option<int>.None.ToResult(Error.NotFound("NOPE"));
if (optionFailure.IsSuccess
    || !optionFailure.TryGetError(out var optionError)
    || optionError.Code != "NOPE")
{
    Fail("option to result conversion");
}

if (successResult.ToOption() != Option<int>.Some(41))
{
    Fail("result to option conversion");
}

var smokePass = SmokeOutcome.FromPass(new SmokeOutcome.Pass(41));
SmokeOutcome smokeFail = new SmokeOutcome.Fail("boom");
if (!smokePass.IsPass || smokePass != SmokeOutcome.FromPass(new SmokeOutcome.Pass(41)))
{
    Fail("generated union equality");
}

if (smokePass.Match(pass => pass.Value.ToString(), _ => "no") != "41"
    || smokeFail.Match(_ => "no", fail => fail.Reason) != "boom")
{
    Fail("generated union match");
}

var genericPass = SmokeGenericOutcome<int>.FromPass(new(42));
SmokeGenericOutcome<string?> genericFail = new SmokeGenericOutcome<string?>.Fail("missing");
if (genericPass.Match(pass => pass.Value, _ => -1) != 42
    || genericPass != SmokeGenericOutcome<int>.FromPass(new(42))
    || genericFail.Match(_ => "yes", fail => fail.Reason) != "missing")
{
    Fail("generated generic union");
}

var nestedPass = SmokeNestedContainer<int>.Outcome<string>.FromPass(new(42, "ok"));
if (!nestedPass.TryGetPass(out var nestedValue)
    || nestedValue.Value != 42
    || nestedPass.Match(pass => pass.Label, fail => fail.Reason) != "ok"
    || nestedPass != SmokeNestedContainer<int>.Outcome<string>.FromPass(new(42, "ok")))
{
    Fail("generated nested generic union");
}

// Contracts: the compile-time generated validator runs after trimming and Native AOT without
// reflection, covering both the success and the failure paths.
var validForm = SmokeFormValidator.Instance.Validate(new SmokeForm { Name = "ok", Age = 30 });
if (!validForm.IsSuccess)
{
    Fail("contract success path");
}

var invalidForm = SmokeFormValidator.Instance.Validate(new SmokeForm { Name = null, Age = 0 });
if (invalidForm.IsSuccess
    || !invalidForm.TryGetError(out var contractErrors)
    || contractErrors is null
    || contractErrors.Issues.Count != 2
    || contractErrors.Issues[0].Field != "Age"
    || contractErrors.Issues[1].Field != "Name")
{
    Fail("contract failure path");
}

// A nested generic contract retains its enclosing constraints in the generated sibling.
var nestedValid = SmokeNestedContracts<string>.FormValidator<int>.Instance.Validate(
    new SmokeNestedContracts<string>.Form<int> { Name = "ok" });
var nestedInvalid = SmokeNestedContracts<string>.FormValidator<int>.Instance.Validate(
    new SmokeNestedContracts<string>.Form<int>());
if (!nestedValid.IsSuccess || !nestedInvalid.TryGetError(out var nestedErrors)
    || nestedErrors is null || nestedErrors.Issues.Count != 1 || nestedErrors.Issues[0].Field != "Name")
{
    Fail("nested generated contract path");
}

// The generated injected child validator is supplied explicitly to its parent, with no
// additional runtime interfaces or reflection even under Native AOT.
var injectedChild = new SmokeNestedContracts<string>.InjectedLineValidator<int>(new SmokeScopedRule());
var injectedParent = new SmokeInjectedOrderValidator(injectedChild);
var injectedFailure = injectedParent.Validate(new SmokeInjectedOrder { Lines = [null, new()] });
if (!injectedFailure.TryGetError(out var injectedErrors) || injectedErrors is null
    || injectedErrors.Issues.Count != 1 || injectedErrors.Issues[0].Field != "Lines[1].Sku"
    || injectedErrors.Issues[0].Code != "SKU")
{
    Fail("generated injected child contract path");
}

if (!injectedParent.Validate(new SmokeInjectedOrder { Lines = [new() { Sku = "ok" }] }).IsSuccess)
{
    Fail("generated injected child contract success");
}

// Fluent contracts: the constructor-built rule chain runs after trimming and Native AOT without
// expression trees, reflection or dynamic code generation.
var fluentSuccess = new SmokeFluentValidator().Validate(new SmokeFluentForm { Name = "ok" });
if (!fluentSuccess.IsSuccess)
{
    Fail("fluent contract success path");
}

var fluentInvalid = new SmokeFluentValidator().Validate(new SmokeFluentForm { Name = "" });
if (fluentInvalid.IsSuccess
    || !fluentInvalid.TryGetError(out var fluentErrors)
    || fluentErrors is null
    || fluentErrors.Issues.Count != 1
    || fluentErrors.Issues[0].Field != "Name"
    || fluentErrors.Issues[0].Code != "Contract.NotEmpty"
    || fluentErrors.Issues[0].Message != "Name is required")
{
    Fail("fluent contract failure path");
}

var fluentAdvisoryReport = fluentInvalid.ToContractValidationReport(_ => ValidationSeverity.Information);
if (!fluentInvalid.IsFailure || fluentAdvisoryReport.HasErrors || !fluentAdvisoryReport.HasInformation
    || fluentAdvisoryReport.Incidents.Count != 1
    || fluentAdvisoryReport.Incidents[0].Issue.Field != "Name"
    || fluentAdvisoryReport.Incidents[0].Severity != ValidationSeverity.Information)
{
    Fail("fluent contract information report path");
}

// Contracts + Mediator: the generated open generic behavior validates the request through the
// generated validator registered in DI, short-circuiting invalid input before the handler.
var validatedPass = await mediator.Send(new SmokeValidatedRequest { Name = "ok" });
if (!validatedPass.TryGetValue(out var validatedText) || validatedText != "validated:ok")
{
    Fail("contract mediator success path");
}

var validatedFail = await mediator.Send(new SmokeValidatedRequest { Name = null });
if (validatedFail.IsSuccess
    || !validatedFail.TryGetError(out var validationError)
    || validationError.Code != "Validation.Failed"
    || validationError.Type != ErrorType.Validation)
{
    Fail("contract mediator failure path");
}

// Resilience: a policy resolved from keyed DI runs a retry over a Result operation under trimming
// and Native AOT.
var resiliencePolicy = scope.ServiceProvider.GetRequiredKeyedService<ResiliencePolicy>("smoke");
var resilienceAttempts = 0;
var resilient = await resiliencePolicy.ExecuteAsync(async _ =>
{
    resilienceAttempts++;
    await Task.Yield();
    return resilienceAttempts == 1
        ? Result<int>.Failure(Error.Timeout("T"))
        : Result<int>.Success(7);
});
if (!resilient.TryGetValue(out var resilientValue) || resilientValue != 7 || resilienceAttempts != 2)
{
    Fail("resilience retry path");
}

// Resilience total deadline: the late result is rejected using a deterministic monotonic clock.
var deadlineSmokeClock = new DeadlineSmokeClock();
var deadlineSmoke = new ResiliencePolicyBuilder()
    .WithTimeProvider(deadlineSmokeClock)
    .Deadline(TimeSpan.FromMinutes(1)).Build();
var deadlineSmokeResult = await deadlineSmoke.ExecuteValueTaskAsync<int, Error>(_ =>
{
    deadlineSmokeClock.Timestamp = TimeSpan.FromMinutes(1).Ticks;
    return ValueTask.FromResult(Result<int, Error>.Success(7));
}, error => error);
if (!deadlineSmokeResult.TryGetError(out var deadlineSmokeError)
    || deadlineSmokeError != ResilienceErrors.DeadlineExceeded())
{
    Fail("resilience total deadline path");
}

// Workflow: a branched pipeline with a compensation, failure and recovery runs under trimming and
// Native AOT.
var workflowCompensatedState = -1;
var workflowSubsequence = WorkflowBuilder<int>.Create()
    .ThenCompensated(
        state => Result<int>.Success(state + 1),
        state =>
        {
            workflowCompensatedState = state;
            return Result.Success();
        })
    .Build();
var workflow = WorkflowBuilder<int>.Create()
    .ThenWorkflow(workflowSubsequence)
    .Branch(
        state => state > 0,
        onTrue: branch => branch
            .Then(state => Result<int>.Success(state * 10))
            .Then(_ => Result<int>.Failure(Error.Failure("WF"))),
        onFalse: branch => branch.Then(state => Result<int>.Success(-1)))
    .Recover((state, error) => Result<int>.Success(state + error.Code.Length))
    .Build();

var workflowObservations = new List<WorkflowObservation>();
var workflowOutcome = await workflow.ExecuteObservedAsync(1, workflowObservations.Add);
if (!workflowObservations.Any(e => e.Operation == WorkflowObservationOperation.Compensation
    && e.Kind == WorkflowObservationKind.Succeeded)
    || workflowObservations[^1].Kind != WorkflowObservationKind.Succeeded)
    Fail("workflow observation path");
if (!workflowOutcome.TryGetValue(out var workflowState)
    || workflowState != 22
    || workflowCompensatedState != 20)
{
    Fail("workflow branching, compensation and recovery path");
}

using (var workflowActivity = new System.Diagnostics.Activity("workflow-aot").Start())
{
    workflowActivity.IsAllDataRequested = true;
    var correlated = await workflow.ExecuteWithActivityAsync(1);
    if (!correlated.IsSuccess || !workflowActivity.Events.Any(e => e.Name == "resultus.workflow.operation"))
        Fail("workflow activity correlation path");
}

var workflowWithoutRecovery = WorkflowBuilder<string>.Create()
    .Then(_ => Result<string>.Failure(Error.Failure("XX")))
    .Build();
var workflowFailure = await workflowWithoutRecovery.ExecuteAsync("none");
if (workflowFailure.IsSuccess
    || !workflowFailure.TryGetError(out var workflowError)
    || workflowError!.Error.Code != "XX")
{
    Fail("workflow failure path");
}

var loopEvents = new List<WorkflowObservation>();
var repeatWorkflow = WorkflowBuilder<int>.Create()
    .RepeatWhile(state => state < 3, 4, body => body.Then(state => Result<int>.Success(state + 1)))
    .Build();
var repeatOutcome = await repeatWorkflow.ExecuteObservedAsync(0, loopEvents.Add);
if (!repeatOutcome.TryGetValue(out var repeatState) || repeatState != 3
    || !loopEvents.Any(e => e.Path == "0/iteration/2/0" && e.Kind == WorkflowObservationKind.Succeeded)
    || !loopEvents.Any(e => e.Operation == WorkflowObservationOperation.Loop))
{
    Fail("bounded workflow iteration");
}

var loopUndoCount = 0;
var boundedWorkflow = WorkflowBuilder<int>.Create()
    .RepeatWhile(_ => true, 2, body => body.ThenCompensated(
        state => Result<int>.Success(state + 1),
        _ => { loopUndoCount++; return Result.Success(); }))
    .Build();
var boundOutcome = await boundedWorkflow.ExecuteAsync(0);
if (!boundOutcome.TryGetError(out var boundError) || boundError is null
    || boundError.Error.Code != "Workflow.IterationLimitExceeded" || loopUndoCount != 2)
{
    Fail("bounded workflow limit and compensation");
}

var fanOut = WorkflowBuilder<int>.Create()
    .Parallel(2, (state, index) => state + index,
        (_, values) => Result<int>.Success(values[0] * 10 + values[1]),
        first => first.Then(value => Result<int>.Success(value + 1)),
        second => second.Then(value => Result<int>.Success(value + 2)))
    .Build();
var fanOutOutcome = await fanOut.ExecuteAsync(10);
if (!fanOutOutcome.TryGetValue(out var fanOutValue) || fanOutValue != 123)
    Fail("Parallel ordered merge failed.");

var fanOutGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
var fanOutCompensations = new List<int>();
var failingFanOut = WorkflowBuilder<int>.Create()
    .Parallel(2, (state, index) => state + index * 10,
        (_, _) => throw new InvalidOperationException("Failed fan-out must not merge."),
        first => first.ThenCompensated(async (value, _) =>
        {
            await fanOutGate.Task;
            return Result<int>.Success(value + 1);
        }, (value, _) =>
        {
            fanOutCompensations.Add(value);
            return Task.FromResult(Result.Success());
        }).Then(_ => Result<int>.Failure(Error.Failure("FIRST"))),
        second => second.ThenCompensated(value => Result<int>.Success(value + 2), value =>
        {
            fanOutCompensations.Add(value);
            return Result.Success();
        }).Then(_ => Result<int>.Failure(Error.Failure("SECOND"))))
    .Build();
var runningFanOut = failingFanOut.ExecuteObservedAsync(10, _ => { }).AsTask();
fanOutGate.SetResult(true);
var failedFanOut = await runningFanOut;
if (!failedFanOut.TryGetError(out var fanOutError) || fanOutError is null
    || fanOutError.Error.Code != "FIRST" || fanOutError.SecondaryErrors.Count != 1
    || fanOutError.SecondaryErrors[0].Code != "SECOND"
    || !fanOutCompensations.SequenceEqual(new[] { 22, 11 }))
    Fail("Parallel compensation and secondary failures failed.");


// Constructor-only structural projection expression construction (not compilation or query execution).
// Expression.Bind for property/member initialization is not trim-safe on this SDK.
var structuralProjection = new SmokeProjectionMapper().Projection();
if (structuralProjection.Body.NodeType != System.Linq.Expressions.ExpressionType.New)
{
    Fail("nested structural projection expression construction");
}

// Mapper: a generated mapper with nested object, collection, Option and conditional mapping runs
// under trimming and Native AOT.
var fallibleMapper = new SmokeFallibleMapper();
var fallibleSuccess = fallibleMapper.Map(new SmokeFallibleInput { Value = "42" });
var fallibleFailure = fallibleMapper.Map(new SmokeFallibleInput { Value = "invalid" });
if (!fallibleSuccess.TryGetValue(out var mappedValue, out _) || mappedValue?.Value != 42
    || fallibleFailure.TryGetValue(out _, out var mappingError) || mappingError.Code != "INVALID_NUMBER")
{
    Fail("generated fallible mapping");
}

var variantMapper = new SmokeUnionMapper();
if (variantMapper.Map(new SmokeUnionInput.Number(41)).Match(onLabel: _ => -1, onCount: count => count.Value) != 42
    || variantMapper.Map(new SmokeUnionInput.Text("ok")).Match(onLabel: label => label.Value, onCount: _ => "") != "ok")
{
    Fail("generated union variant mapping");
}


var reverseMapper = new SmokeReverseMapper();
var reverseDto = reverseMapper.ToDto(new SmokeReverseCustomer
{
    Number = new(int.MinValue), Note = null, Local = "original",
});
var reverseCustomer = reverseMapper.ToCustomer(reverseDto);
if (reverseDto.Id != int.MinValue || reverseDto.Note is not null
    || reverseCustomer.Number.Value != int.MinValue || reverseCustomer.Note is not null
    || reverseCustomer.Local != "default"
    || reverseMapper.ToCustomer(new SmokeReverseDto(int.MaxValue, "memo")).Note != "memo")
{
    Fail("explicit reverse mapping");
}

var smokeMapper = new SmokeOrderMapper();
var mappedOrder = smokeMapper.ToDto(new SmokeOrder
{
    Id = 7,
    Customer = new SmokeCustomer { Name = "Ann" },
    Lines = new List<SmokeLine> { new() { Sku = "A", Quantity = 2 } },
    Count = Option<int>.Some(3),
    Note = Option<string>.Some("gift"),
    IncludeSecret = false,
    Secret = "hidden",
    Status = SmokeStatus.Open,
    Numbers = [3],
    Counts = new Dictionary<string, int> { ["a"] = 4 },
});
if (mappedOrder.Id != 7
    || mappedOrder.Customer?.Name != "Ann"
    || mappedOrder.CustomerName != "Ann"
    || mappedOrder.Lines.Count != 1
    || mappedOrder.Lines[0].Sku != "A"
    || mappedOrder.Lines[0].Quantity != 2
    || !mappedOrder.Count.IsSome
    || mappedOrder.Count.GetValueOrDefault() != 3
    || mappedOrder.Note.GetValueOrDefault() != "gift"
    || mappedOrder.Secret is not null
    || mappedOrder.StatusText != "Open"
    || mappedOrder.Numbers.Count != 1
    || !mappedOrder.Numbers.Contains(3)
    || mappedOrder.Counts["a"] != 4)
{
    Fail("mapper mapping path");
}

var mappedWithoutCustomer = smokeMapper.ToDto(new SmokeOrder
{
    Id = 1,
    Customer = null,
    Lines = [],
    Count = Option<int>.None,
    Note = Option<string>.None,
    IncludeSecret = true,
    Secret = "visible",
});
if (mappedWithoutCustomer.Customer is not null
    || mappedWithoutCustomer.CustomerName is not null
    || mappedWithoutCustomer.Lines.Count != 0
    || mappedWithoutCustomer.Count.IsSome
    || mappedWithoutCustomer.Note.IsSome
    || mappedWithoutCustomer.Secret != "visible"
    || mappedWithoutCustomer.Numbers.Count != 0
    || mappedWithoutCustomer.Counts.Count != 0)
{
    Fail("mapper conditional and null path");
}

var mappedCustomer = smokeMapper.ToCustomerDto(new SmokeCustomer { Name = "Ann" });
if (smokeMapper.ToCustomerDto(null) is not null
    || mappedCustomer?.Name != "Ann")
{
    Fail("mapper nullable source path");
}

var updateTarget = new SmokeCustomerDto { Name = "old" };
var sameUpdateTarget = updateTarget;
smokeMapper.UpdateCustomer(new SmokeCustomer { Name = "new" }, updateTarget);
if (!ReferenceEquals(updateTarget, sameUpdateTarget) || updateTarget.Name != "new")
{
    Fail("mapper existing target update");
}

var import = await SmokeImport().TraverseParallelFailFastAsync(static (value, _) => Task.FromResult(
    value == 0 ? Result<int, string?>.Failure(null) : Result<int, string?>.Success(value)), 2);
if (!import.TryGetError(out var importError) || importError is not null)
{
    Fail("parallel fail-fast typed null error");
}

var imported = await SmokeImport().TraverseParallelFailFastAsync(static (value, _) =>
    Task.FromResult(Result<int>.Success(value)), 2);
if (!imported.TryGetValue(out var importedRows) || importedRows is null || !importedRows.SequenceEqual(new[] { 41, 0, 42 }))
{
    Fail("parallel fail-fast successful ordering");
}

// Run the extra generated mediator dispatches after the original global trace assertions.
await SelectedContractSmoke.RunAsync();

Console.WriteLine("aot-smoke: all assertions passed");
return 0;

// Sends a union value through its converter's write/read cycle and returns exactly what the write
// produced. The converter is bound to source-generated metadata, so no reflection runs under AOT.
static async IAsyncEnumerable<int> SmokeImport()
{
    await Task.CompletedTask;
    yield return 41;
    yield return 0;
    yield return 42;
}

static string RoundTripUnionJson<T>(JsonConverter<T> converter, T value, JsonSerializerOptions options)
{
    using var stream = new MemoryStream();
    using (var writer = new Utf8JsonWriter(stream))
    {
        converter.Write(writer, value, options);
    }

    var json = Encoding.UTF8.GetString(stream.ToArray());
    var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
    if (!reader.Read())
    {
        Fail("empty union JSON payload");
    }

    var parsed = converter.Read(ref reader, typeof(T), options);
    if (!EqualityComparer<T>.Default.Equals(parsed, value))
    {
        Fail($"union round trip changed the payload: '{json}'");
    }

    return json;
}

// Exercises strict envelopes without invoking reflection-based serializer metadata resolution.
static void ExpectUnionJsonRejection<T>(JsonConverter<T> converter, string json, JsonSerializerOptions options)
{
    var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
    if (!reader.Read())
    {
        Fail("empty strict union JSON payload");
    }

    try
    {
        converter.Read(ref reader, typeof(T), options);
    }
    catch (JsonException)
    {
        return;
    }

    Fail("strict union converter accepted malformed envelope");
}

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

static void AssertRejectedEnvelope<T>(JsonConverter<T> converter, string json)
{
    var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
    reader.Read();

    try
    {
        _ = converter.Read(ref reader, typeof(T), new JsonSerializerOptions());
        Fail("strict converter accepted a malformed envelope");
    }
    catch (JsonException)
    {
        // Expected.
    }
}

static void Fail(string reason)
{
    Console.Error.WriteLine($"aot-smoke: {reason}");
    Environment.Exit(1);
}

[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(ConsumerCarrier))]
internal sealed partial class SmokeJsonContext : JsonSerializerContext;

/// <summary>A carrier payload making the closed generic result reachable for the context.</summary>
internal sealed record ConsumerCarrier(int Tag, Result<int> Result);

/// <summary>A generated discriminated union exercised under trimming and Native AOT.</summary>
[Union]
public partial record SmokeOutcome
{
    /// <summary>The successful alternative.</summary>
    /// <param name="Value">The value.</param>
    public sealed record Pass(int Value);

    /// <summary>The failed alternative.</summary>
    /// <param name="Reason">The reason.</param>
    public sealed record Fail(string Reason);
}

/// <summary>A generic generated union exercised under trimming and Native AOT.</summary>
/// <typeparam name="T">The successful value type.</typeparam>
[Union]
public partial record SmokeGenericOutcome<T>
{
    /// <summary>The successful alternative.</summary>
    /// <param name="Value">The value.</param>
    public sealed record Pass(T Value);

    /// <summary>The failed alternative.</summary>
    /// <param name="Reason">The reason.</param>
    public sealed record Fail(string Reason);
}

/// <summary>A containing declaration for a generated nested generic union exercised under Native AOT.</summary>
internal static partial class SmokeNestedContainer<T> where T : struct
{
    [Union]
    public sealed partial record Outcome<U> where U : class
    {
        public sealed record Pass(T Value, U Label);
        public sealed record Fail(string Reason);
    }
}

/// <summary>A generated contract validator exercised under trimming and Native AOT.</summary>
[Contract]
internal sealed class SmokeForm
{
    [ContractRequired]
    public string? Name { get; set; }

    [ContractRange(18, 120)]
    public int Age { get; set; }
}

/// <summary>Generic container for a nested generated contract exercised under Native AOT.</summary>
internal static partial class SmokeNestedContracts<T> where T : class
{
    [Contract]
    internal sealed class Form<TTag> where TTag : struct
    {
        [ContractRequired]
        public T? Name { get; set; }
    }

    [Contract]
    internal sealed class InjectedLine<TTag> where TTag : struct
    {
        [ContractRule(typeof(SmokeScopedRule), Inject = true, Code = "SKU")]
        public string Sku { get; set; } = "";
    }
}

/// <summary>An explicitly injected rule in the generated AOT contract.</summary>
internal sealed class SmokeScopedRule : IContractRule<string>
{
    public bool TryValidate(string value, out string? errorMessage)
    {
        errorMessage = "Required";
        return value.Length > 0;
    }
}

/// <summary>Generated order validator with a concrete injected generic collection child.</summary>
[Contract]
internal sealed class SmokeInjectedOrder
{
    public SmokeNestedContracts<string>.InjectedLine<int>?[] Lines { get; set; } = [];
}

/// <summary>A fluent contract form exercised under trimming and Native AOT.</summary>
internal sealed class SmokeFluentForm
{
    public string? Name { get; set; }
}

/// <summary>A constructor-configured fluent validator with no reflection or dynamic code.</summary>
internal sealed class SmokeFluentValidator : ContractValidator<SmokeFluentForm>
{
    public SmokeFluentValidator()
        => RuleFor(x => x.Name).NotEmpty().WithMessage("{PropertyName} is required");
}

/// <summary>A contract request validated through the mediator pipeline under trimming and Native AOT.</summary>
[Contract]
public sealed class SmokeValidatedRequest : IRequest<Result<string>>
{
    /// <summary>The required name.</summary>
    [ContractRequired]
    public string? Name { get; set; }
}

/// <summary>Handles <see cref="SmokeValidatedRequest"/>.</summary>
public sealed class SmokeValidatedRequestHandler : IRequestHandler<SmokeValidatedRequest, Result<string>>
{
    /// <summary>Returns the accepted name.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The response.</returns>
    public ValueTask<Result<string>> Handle(SmokeValidatedRequest request, CancellationToken cancellationToken)
        => new(Result<string>.Success("validated:" + request.Name));
}

/// <summary>A request handled through the mediator.</summary>
public sealed record Greet(string Name) : IRequest<Result<string>>;

/// <summary>The single handler for <see cref="Greet"/>.</summary>
public sealed class GreetHandler : IRequestHandler<Greet, Result<string>>
{
    /// <summary>Handles one <see cref="Greet"/> request.</summary>
    /// <param name="request">The request to handle.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The greeting result.</returns>
    public ValueTask<Result<string>> Handle(Greet request, CancellationToken cancellationToken)
        => new(request.Name.Length == 0
            ? Result<string>.Failure(Error.Failure("EMPTY", "name is empty"))
            : Result<string>.Success("hello " + request.Name));
}

/// <summary>Marker for intentionally excluded AOT smoke components.</summary>
public sealed class SmokeExcludedMediatorModule { }

/// <summary>An alternative handler that must be omitted before duplicate detection in native builds.</summary>
[MediatorModule(typeof(SmokeExcludedMediatorModule))]
public sealed class ExcludedGreetHandler : IRequestHandler<Greet, Result<string>>
{
    /// <inheritdoc />
    public ValueTask<Result<string>> Handle(Greet request, CancellationToken cancellationToken)
        => throw new InvalidOperationException("The excluded handler must never be dispatched.");
}

/// <summary>A notification published by the opt-in collecting strategy.</summary>
public sealed record SmokeNotification : INotification;

/// <summary>Fails first in generated notification order.</summary>
public sealed class SmokeNotificationFailure : INotificationHandler<SmokeNotification>
{
    /// <inheritdoc />
    public ValueTask Handle(SmokeNotification notification, CancellationToken cancellationToken)
        => throw new InvalidOperationException("first");
}

/// <summary>Completes after the first failure in generated notification order.</summary>
public sealed class SmokeNotificationSuccess : INotificationHandler<SmokeNotification>
{
    /// <summary>Gets whether this handler was dispatched.</summary>
    public static bool Called { get; private set; }

    /// <inheritdoc />
    public ValueTask Handle(SmokeNotification notification, CancellationToken cancellationToken)
    {
        Called = true;
        return default;
    }
}

/// <summary>A streaming request dispatched through a generated behavior.</summary>
public sealed record SmokeNumbers : IStreamRequest<int>;

/// <summary>Returns a lazy stream and records when its enumeration is disposed.</summary>
public sealed class SmokeNumbersHandler : IStreamRequestHandler<SmokeNumbers, int>
{
    /// <summary>Gets whether the stream has been disposed.</summary>
    public static bool Disposed { get; private set; }

    /// <inheritdoc />
    public async IAsyncEnumerable<int> Handle(
        SmokeNumbers request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        try
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            yield return 41;
            yield return 99;
        }
        finally
        {
            Disposed = true;
        }
    }
}

/// <summary>Transforms stream elements without materializing the sequence.</summary>
public sealed class SmokeStreamBehavior : IStreamPipelineBehavior<SmokeNumbers, int>
{
    /// <inheritdoc />
    public async IAsyncEnumerable<int> Handle(
        SmokeNumbers request,
        StreamHandlerDelegate<SmokeNumbers, int> next,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var value in next(request, cancellationToken).WithCancellation(cancellationToken))
        {
            yield return value + 1;
        }
    }
}

/// <summary>One open generic behavior closed by the generator for every request.</summary>
public sealed class GreetBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <summary>Counts the invocation and continues the pipeline.</summary>
    /// <param name="request">The request being dispatched.</param>
    /// <param name="next">The next pipeline step.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The response produced by the rest of the pipeline.</returns>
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

/// <summary>A customer entity mapped by the generated mapper under trimming and Native AOT.</summary>
public sealed class SmokeCustomer
{
    /// <summary>Gets or sets the customer name.</summary>
    public string Name { get; set; } = "";
}

/// <summary>The customer DTO produced by the generated mapper.</summary>
public sealed class SmokeCustomerDto
{
    /// <summary>Gets or sets the customer name.</summary>
    public string Name { get; set; } = "";
}

/// <summary>An order line entity mapped by the generated mapper.</summary>
public sealed class SmokeLine
{
    /// <summary>Gets or sets the SKU.</summary>
    public string Sku { get; set; } = "";

    /// <summary>Gets or sets the quantity.</summary>
    public int Quantity;
}

/// <summary>The order line DTO produced by the generated mapper.</summary>
public sealed class SmokeLineDto
{
    /// <summary>Gets or sets the SKU.</summary>
    public string Sku { get; set; } = "";

    /// <summary>Gets or sets the quantity.</summary>
    public int Quantity;
}

/// <summary>An order entity mapped by the generated mapper.</summary>
public sealed class SmokeOrder
{
    /// <summary>Gets or sets the order id.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the optional customer.</summary>
    public SmokeCustomer? Customer { get; set; }

    /// <summary>Gets or sets the order lines.</summary>
    public List<SmokeLine> Lines { get; set; } = [];

    /// <summary>Gets or sets the optional count.</summary>
    public Option<int> Count { get; set; }

    /// <summary>Gets or sets the optional note.</summary>
    public Option<string> Note { get; set; }

    /// <summary>Gets or sets whether the secret is included.</summary>
    public bool IncludeSecret { get; set; }

    /// <summary>Gets or sets the secret value.</summary>
    public string Secret { get; set; } = "";

    /// <summary>Gets or sets the status (field mapped through enum/string).</summary>
    public SmokeStatus Status = SmokeStatus.Open;

    /// <summary>Gets or sets the numbers mapped to a set.</summary>
    public List<int> Numbers { get; set; } = [];

    /// <summary>Gets or sets the counts mapped to a read-only dictionary.</summary>
    public Dictionary<string, int> Counts { get; set; } = [];
}

/// <summary>The order DTO produced by the generated mapper.</summary>
public sealed class SmokeOrderDto
{
    /// <summary>Gets or sets the order id.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the flattened customer name.</summary>
    public string? CustomerName { get; set; }

    /// <summary>Gets or sets the status text.</summary>
    public string StatusText { get; set; } = "";

    /// <summary>Gets or sets the numbers as a set.</summary>
    public HashSet<int> Numbers { get; set; } = [];

    /// <summary>Gets or sets the counts as a read-only dictionary.</summary>
    public IReadOnlyDictionary<string, int> Counts { get; set; } = new Dictionary<string, int>();

    /// <summary>Gets or sets the optional customer.</summary>
    public SmokeCustomerDto? Customer { get; set; }

    /// <summary>Gets or sets the order lines.</summary>
    public IReadOnlyList<SmokeLineDto> Lines { get; set; } = [];

    /// <summary>Gets or sets the optional count.</summary>
    public Option<long> Count { get; set; }

    /// <summary>Gets or sets the optional note.</summary>
    public Option<string> Note { get; set; }

    /// <summary>Gets or sets the optional secret.</summary>
    public string? Secret { get; set; }
}

/// <summary>A generated mapper exercised under trimming and Native AOT.</summary>
[Mapper]
public partial class SmokeOrderMapper
{
    /// <summary>Maps a smoke order to its DTO.</summary>
    /// <param name="source">The order to map.</param>
    /// <returns>The mapped DTO.</returns>
    [MapCondition("Secret", "IncludeSecret")]
    [MapProperty("Status", "StatusText")]
    public partial SmokeOrderDto ToDto(SmokeOrder source);

    /// <summary>Maps an optional customer, returning null for a null source.</summary>
    /// <param name="source">The customer to map, or null.</param>
    /// <returns>The mapped customer, or null.</returns>
    public partial SmokeCustomerDto? ToCustomerDto(SmokeCustomer? source);

    /// <summary>Updates an existing customer DTO.</summary>
    /// <param name="source">The customer to map.</param>
    /// <param name="target">The existing destination.</param>
    public partial void UpdateCustomer(SmokeCustomer source, SmokeCustomerDto target);
}

/// <summary>Order status mapped through enum/string conversion in the AOT smoke.</summary>
public enum SmokeStatus
{
    /// <summary>Order is open.</summary>
    Open,

    /// <summary>Order is closed.</summary>
    Closed,
}

/// <summary>Input for the generated fallible mapping smoke test.</summary>
public sealed class SmokeFallibleInput
{
    /// <summary>Gets or sets the source value.</summary>
    public string Value { get; set; } = "";
}

/// <summary>Output for the generated fallible mapping smoke test.</summary>
public sealed class SmokeFallibleOutput
{
    /// <summary>Gets or sets the converted value.</summary>
    public int Value { get; set; }
}

/// <summary>A mapper exercising success and failure under Native AOT.</summary>
[Mapper]
public partial class SmokeFallibleMapper
{
    /// <summary>Maps the input using a Result-returning converter.</summary>
    /// <param name="input">The source instance.</param>
    /// <returns>The converted instance or a validation error.</returns>
    [MapFallible]
    public partial Result<SmokeFallibleOutput> Map(SmokeFallibleInput input);

    [MapConverter]
    private static Result<int> Parse(string input) => int.TryParse(input, out var value)
        ? Result<int>.Success(value)
        : Result<int>.Failure(Error.Validation("INVALID_NUMBER"));
}

/// <summary>Source child for a nested structural projection expression.</summary>
public sealed class SmokeProjectionChild
{
    /// <summary>The source value.</summary>
    public int Value { get; set; }
}

/// <summary>Source root for a nested structural projection expression.</summary>
public sealed class SmokeProjectionSource
{
    /// <summary>Optional nested child.</summary>
    public SmokeProjectionChild? Child { get; set; }
}

/// <summary>Nested target DTO for a structural projection expression.</summary>
public sealed class SmokeProjectionChildDto
{
    /// <summary>Initializes the constructor-only projection child.</summary>
    public SmokeProjectionChildDto(long Value) => this.Value = Value;

    /// <summary>The converted value.</summary>
    public long Value { get; }
}

/// <summary>Target root for a nested structural projection expression.</summary>
public sealed class SmokeProjectionTarget
{
    /// <summary>Initializes the constructor-only projection root.</summary>
    public SmokeProjectionTarget(SmokeProjectionChildDto? Child) => this.Child = Child;

    /// <summary>Optional nested mapped child.</summary>
    public SmokeProjectionChildDto? Child { get; }
}

/// <summary>Generates a nested expression without executing it under Native AOT.</summary>
[Mapper]
public partial class SmokeProjectionMapper
{
    /// <summary>Constructs the expression tree.</summary>
    public partial System.Linq.Expressions.Expression<Func<SmokeProjectionSource, SmokeProjectionTarget>> Projection();
}

// Explicit variant converters: generated unions and the mapper are compiled together.
[Union]
internal partial record SmokeUnionInput
{
    public sealed record Number(int Value);
    public sealed record Text(string Value);
}

[Union]
internal partial record SmokeUnionOutput
{
    public sealed record Label(string Value);
    public sealed record Count(int Value);
}

[Mapper]
internal partial class SmokeUnionMapper
{
    internal partial SmokeUnionOutput Map(SmokeUnionInput source);

    [MapConverter]
    private static SmokeUnionOutput.Count ToCount(SmokeUnionInput.Number source) => new(source.Value + 1);

    [MapConverter]
    private static SmokeUnionOutput.Label ToLabel(SmokeUnionInput.Text source) => new(source.Value);
}

internal readonly record struct SmokeReverseNumber(int Value);

internal sealed class SmokeReverseCustomer
{
    public SmokeReverseNumber Number { get; init; }
    public string? Note { get; init; }
    public string Local { get; init; } = "default";
}

internal sealed record SmokeReverseDto(int Id, string? Note);

[Mapper, MapStrictSource(true), MapStrictTarget(true)]
internal partial class SmokeReverseMapper
{
    [MapProperty("Number", "Id"), MapIgnoreSource("Local")]
    internal partial SmokeReverseDto ToDto(SmokeReverseCustomer source);

    [MapProperty("Id", "Number"), MapIgnoreTarget("Local")]
    internal partial SmokeReverseCustomer ToCustomer(SmokeReverseDto source);

    [MapConverter]
    private static int Encode(SmokeReverseNumber source) => source.Value;

    [MapConverter]
    private static SmokeReverseNumber Decode(int source) => new(source);
}

file sealed class DeadlineSmokeClock : TimeProvider
{
    internal long Timestamp { get; set; }
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => Timestamp;
}
