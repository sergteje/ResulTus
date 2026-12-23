// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Analyzers.Tests;

/// <summary>
/// Tests for <c>RESULT009</c>: a direct call to a <c>ResulTus.Error</c> factory that carries a
/// code, instead of a generated <c>[ResultErrors]</c> factory.
/// </summary>
public class InlineErrorFactoryTests
{
    private const string DirectCallsSource = """
        using System;
        using ResulTus;

        public static class Subject
        {
            public static Error NotFound() => Error.NotFound("MISSING", "not here");

            public static Error Failure() => Error.Failure("BROKEN");

            public static Error Validation() => Error.Validation("INVALID");

            public static Error Unexpected() => Error.Unexpected("OOPS");

            public static Error FromException(Exception exception) => Error.FromException(exception);

            public static Error None() => Error.None;
        }
        """;

    /// <summary>
    /// GIVEN four direct calls to code-carrying <c>Error</c> factories
    /// WHEN the analyzer runs
    /// THEN it MUST report <c>RESULT009</c> once per call and name the factory in each message.
    /// </summary>
    [Fact]
    public async Task DirectErrorFactories_ShouldReportResult009()
    {
        var diagnostics = await AnalyzerHarness.AnalyzeRuleAsync(
            new InlineErrorFactoryAnalyzer(),
            DirectCallsSource,
            "RESULT009");

        diagnostics.Should().HaveCount(4);
        diagnostics.Select(diagnostic => diagnostic.GetMessage()).Should().Contain(message => message.Contains("NotFound"));
        diagnostics.Select(diagnostic => diagnostic.GetMessage()).Should().Contain(message => message.Contains("Failure"));
        diagnostics.Select(diagnostic => diagnostic.GetMessage()).Should().Contain(message => message.Contains("Validation"));
        diagnostics.Select(diagnostic => diagnostic.GetMessage()).Should().Contain(message => message.Contains("Unexpected"));
    }

    /// <summary>
    /// GIVEN a direct call to <c>Error.FromException</c> or a read of <c>Error.None</c>
    /// WHEN the analyzer runs
    /// THEN it MUST report nothing, because neither creates an error from a code.
    /// </summary>
    [Fact]
    public async Task NonCodeErrorHelpers_ShouldNotReport()
    {
        const string Source = """
            using System;
            using ResulTus;

            public static class OnlyHelpers
            {
                public static Error Convert(Exception exception) => Error.FromException(exception);

                public static Error Empty() => Error.None;
            }
            """;

        var diagnostics = await AnalyzerHarness.AnalyzeRuleAsync(
            new InlineErrorFactoryAnalyzer(),
            Source,
            "RESULT009");

        diagnostics.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN a user type also named <c>Error</c> with a static factory method
    /// WHEN the analyzer runs
    /// THEN it MUST report nothing, because the rule only matches <c>ResulTus.Error</c>.
    /// </summary>
    [Fact]
    public async Task UnrelatedErrorType_ShouldNotReport()
    {
        const string Source = """
            namespace Custom;

            public sealed class Error
            {
                public static Error NotFound(string code) => new();
            }

            public static class Subject
            {
                public static Error Missing() => Error.NotFound("MISSING");
            }
            """;

        var diagnostics = await AnalyzerHarness.AnalyzeRuleAsync(
            new InlineErrorFactoryAnalyzer(),
            Source,
            "RESULT009");

        diagnostics.Should().BeEmpty();
    }
}
