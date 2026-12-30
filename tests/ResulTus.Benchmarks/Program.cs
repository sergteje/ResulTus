// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Configs;
using BenchmarkDotNet.ConsoleArguments;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Running;
using ResulTus.Benchmarks;

// Validate the observable creation/allocation fixtures without timing.
if (args is ["--verify-core-creation-fixtures"])
{
    new ResultCreationBenchmark().Setup();
    new AllocationBenchmark().Setup();
    Console.WriteLine("Observable core creation and allocation fixtures passed.");
    return;
}

// Validate only the inputs and untimed correctness checks; never start BenchmarkDotNet here.
if (args is ["--verify-strict-envelope-fixtures"])
{
    foreach (var sourceGenerated in new[] { false, true })
    {
        foreach (var scenario in StrictEnvelopeReadBenchmark.Scenarios)
            new StrictEnvelopeReadBenchmark { Scenario = scenario, SourceGenerated = sourceGenerated }.Setup();
        foreach (var scenario in StrictEnvelopeInvalidBenchmark.Scenarios)
            new StrictEnvelopeInvalidBenchmark { Scenario = scenario, SourceGenerated = sourceGenerated }.Setup();
    }

    return;
}

// Validate the added fixtures without running or timing BenchmarkDotNet.
if (args is ["--verify-wave4-fixtures"])
{
    foreach (var scenario in new[] { "Success", "EarlyFailure", "LateFailure" })
    {
        new FallibleMapperBenchmark { Scenario = scenario }.Setup();
        new ContractContextBenchmark { Scenario = scenario, Lines = 16 }.Setup();
    }

    foreach (var count in new[] { 1024, 16384 })
        foreach (var mixed in new[] { false, true })
            await new TraversalReportBenchmark { Count = count, Mixed = mixed }.Setup();

    foreach (var failureStep in new[] { 0, 1, 3 })
        await new WorkflowCompositionBenchmark { FailureStep = failureStep }.Setup();

    await new ResilienceDeadlineBenchmark().Validate();

    var mediator = new MediatorDispatchBenchmark();
    mediator.Setup();
    mediator.Cleanup();

    return;
}

// The command line is parsed into filters and applied on top of DefaultConfig, so that
// `--filter` keeps working for the explicit Run<T>() calls below. ConfigParser on its own
// returns a sparse config with no logger and no column providers, which would print nothing.
// A rejected option makes it return no config at all after printing the error and the usage,
// so the null check turns what used to be a NullReferenceException into a plain non-zero exit.
var parsed = ConfigParser.Parse(args, ConsoleLogger.Default);
if (parsed.config is null)
{
    Console.Error.WriteLine("BenchmarkDotNet rejected the command line (see the error and usage above); nothing was run.");
    Environment.Exit(1);
}

var config = ManualConfig.Create(DefaultConfig.Instance)
    .AddFilter(parsed.config.GetFilters().ToArray());

BenchmarkRunner.Run<ResultCreationBenchmark>(config);
BenchmarkRunner.Run<ResultMatchBenchmark>(config);
BenchmarkRunner.Run<AllocationBenchmark>(config);
BenchmarkRunner.Run<FailurePathAllocationBenchmark>(config);
BenchmarkRunner.Run<CollectionOperationBenchmark>(config);
BenchmarkRunner.Run<SerializationOperationBenchmark>(config);
BenchmarkRunner.Run<StrictEnvelopeReadBenchmark>(config);
BenchmarkRunner.Run<StrictEnvelopeInvalidBenchmark>(config);
BenchmarkRunner.Run<LoggingOperationBenchmark>(config);
BenchmarkRunner.Run<ValidationOperationBenchmark>(config);
BenchmarkRunner.Run<ContractFluentBenchmark>(config);
ArrayTraversalBenchmark.PrintLayoutTable();
BenchmarkRunner.Run<ArrayTraversalBenchmark>(config);
BenchmarkRunner.Run<GenericTierTraversalBenchmark>(config);
BenchmarkRunner.Run<HttpClientMacroBenchmark>(config);
BenchmarkRunner.Run<MediatorDispatchBenchmark>(config);
BenchmarkRunner.Run<MapperBenchmark>(config);
BenchmarkRunner.Run<FallibleMapperBenchmark>(config);
BenchmarkRunner.Run<TraversalReportBenchmark>(config);
BenchmarkRunner.Run<ContractContextBenchmark>(config);
BenchmarkRunner.Run<WorkflowCompositionBenchmark>(config);
BenchmarkRunner.Run<ResilienceDeadlineBenchmark>(config);
