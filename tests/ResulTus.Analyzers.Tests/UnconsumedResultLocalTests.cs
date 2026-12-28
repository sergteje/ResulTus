// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Analyzers.Tests;

/// <summary>Exercises conservative local-result dataflow diagnostics.</summary>
public sealed class UnconsumedResultLocalTests
{
    private const string Preamble = """
        using System;
        using System.Threading.Tasks;
        using ResulTus;
        using ResulTus.Extensions;
        public static class Subject
        {
            private static Result<int> Read() => Result<int>.Success(1);
            private static Task<Result<int>> ReadAsync() => Task.FromResult(Read());
            private static void Consume(Result<int> result) { }
        """;

    /// <summary>Unused locals and immediately overwritten initializers are diagnosed, including awaits.</summary>
    [Fact]
    public async Task GivenLostLocals_WhenAnalyzed_ThenReportsInitializers()
    {
        const string body = """
            public static async Task Test()
            {
                var unread = Read();
                var overwritten = Read();
                overwritten = Read();
                Consume(overwritten);
                var awaited = await ReadAsync();
            }
            }
            """;
        var diagnostics = await Analyze(body);
        diagnostics.Select(d => d.GetMessage()).Should().BeEquivalentTo(
            "The result assigned to 'unread' is never read before it is lost",
            "The result assigned to 'overwritten' is never read before it is lost",
            "The result assigned to 'awaited' is never read before it is lost");
    }

    /// <summary>Returns, arguments, guards, explicit discards and read-before-write are considered uses.</summary>
    [Fact]
    public async Task GivenConsumedLocals_WhenAnalyzed_ThenNoDiagnostic()
    {
        const string body = """
            public static Result<int> Test(bool condition)
            {
                var guard = Read();
                if (guard.IsFailure) return guard;
                var passed = Read();
                Consume(passed);
                var discard = Read();
                _ = discard;
                var update = Read();
                update = update.Map(x => x + 1);
                var uncertain = Read();
                if (condition) uncertain = Read();
                Consume(uncertain);
                var loop = Read();
                while (condition) { loop = Read(); condition = false; }
                Consume(loop);
                var returned = Read();
                return returned;
            }
            }
            """;
        (await Analyze(body)).Should().BeEmpty();
    }

    /// <summary>Captured locals, multiple declarators and storage defaults do not cause false positives.</summary>
    [Fact]
    public async Task GivenUncertainFlow_WhenAnalyzed_ThenNoDiagnostic()
    {
        const string body = """
            public static void Test()
            {
                var captured = Read();
                Action later = () => Consume(captured);
                captured = Read();
                later();
                Result<int> first = Read(), second = first;
                first = Read();
                Consume(first);
                Consume(second);
                Result<int> storage = default;
                storage = Read();
                Consume(storage);
                var _ = Read();
            }
            }
            """;
        (await Analyze(body)).Should().BeEmpty();
    }

    /// <summary>The analyzer remains safe on incomplete source.</summary>
    [Fact]
    public async Task GivenBrokenCode_WhenAnalyzed_ThenDoesNotCrash()
    {
        var diagnostics = await AnalyzerHarness.AnalyzeBrokenSourceAsync(
            new UnconsumedResultLocalAnalyzer(), Preamble + "\npublic static void Broken() { var x = Unknown(); } }");
        diagnostics.Should().NotContain(d => d.Id == "AD0001");
    }

    private static Task<System.Collections.Immutable.ImmutableArray<Diagnostic>> Analyze(string body)
        => AnalyzerHarness.AnalyzeRuleAsync(new UnconsumedResultLocalAnalyzer(),
            Preamble + "\n" + body, "RESULT010");
}
