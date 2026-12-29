// Copyright (c) ResulTus. All rights reserved.

using CsCheck;
using System.Globalization;

namespace ResulTus.TestInfrastructure;

/// <summary>Runs a bounded, single-stream CsCheck generation loop, retaining exact replay seeds.</summary>
internal static class PropertyChecks
{
    internal const string DefaultSeed = "0N0XIzNsQ0O2";
    internal const int DefaultIterations = 256;
    private const int MaxIterations = 10_000;

    internal static void Run<T>(Gen<T> generator, Action<T> property, Func<T, string> describe,
        string? seed = null, int? iterations = null)
    {
        var startingSeed = seed ?? Environment.GetEnvironmentVariable("RESULTUS_PROPERTY_SEED") ?? DefaultSeed;
        var count = iterations ?? ReadIterations();
        if (count is < 1 or > MaxIterations)
            throw new ArgumentOutOfRangeException(nameof(iterations));

        var random = PCG.Parse(startingSeed);
        for (var index = 0; index < count; index++)
        {
            // Capture before generation, so even a failure late in the stream is directly replayable.
            var replay = random.ToString();
            var value = generator.Generate(random, null, out _);
            try
            {
                property(value);
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    $"Property failed at iteration {index + 1}; replay seed: {replay}; counterexample: {describe(value)}. "
                    + $"Set RESULTUS_PROPERTY_SEED={replay} and RESULTUS_PROPERTY_ITERATIONS=1.",
                    exception);
            }
        }
    }

    private static int ReadIterations()
    {
        var setting = Environment.GetEnvironmentVariable("RESULTUS_PROPERTY_ITERATIONS");
        return setting is null
            ? DefaultIterations
            : int.Parse(setting, NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
