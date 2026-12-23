// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.SourceGenerators.Tests;

/// <summary>
/// Tests for generated error code constants (<c>RESULTGEN002</c>-<c>RESULTGEN004</c> included) and
/// message template placeholder validation.
/// </summary>
public class ErrorCodesAndTemplateTests
{
    /// <summary>
    /// GIVEN a <c>[ResultErrors]</c> type with two factories
    /// WHEN the generator runs and a consumer reads the generated constants
    /// THEN the constants MUST exist with the declared codes and the factories MUST keep working.
    /// </summary>
    [Fact]
    public void Factories_ShouldGenerateCodeConstants()
    {
        const string Source = """
            using System;
            using ResulTus;

            namespace Sample;

            [ResultErrors]
            public static partial class UserErrors
            {
                [ErrorFactory("USER_NOT_FOUND", ErrorType.NotFound, "User {id} not found")]
                public static partial Error NotFound(Guid id);

                [ErrorFactory("INVALID_EMAIL", ErrorType.Validation, "Email is invalid")]
                public static partial Error InvalidEmail();
            }

            public static class Probe
            {
                public static string Codes()
                    => UserErrors.NotFoundCode + "|" + UserErrors.InvalidEmailCode;
            }
            """;

        var run = GeneratorHarness.Run(Source);

        run.ShouldCompile();
        run.Text.Should().Contain("public const string NotFoundCode = \"USER_NOT_FOUND\";");
        run.Text.Should().Contain("public const string InvalidEmailCode = \"INVALID_EMAIL\";");

        var error = run.InvokeError("Sample.UserErrors", "NotFound", Guid.Empty);
        error.Code.Should().Be("USER_NOT_FOUND");
    }

    /// <summary>
    /// GIVEN overloaded factories that share a method name and code
    /// WHEN the generator runs
    /// THEN it MUST emit one constant for the shared method name.
    /// </summary>
    [Fact]
    public void OverloadsWithSameCode_ShouldEmitOneConstant()
    {
        const string Source = """
            using System;
            using ResulTus;

            namespace Sample;

            [ResultErrors]
            public static partial class SharedErrors
            {
                [ErrorFactory("SHARED", ErrorType.Failure, "Failed without an id")]
                public static partial Error Failed();

                [ErrorFactory("SHARED", ErrorType.Failure, "Failed for {id}")]
                public static partial Error Failed(int id);
            }
            """;

        var run = GeneratorHarness.Run(Source);

        run.ShouldCompile();
        run.Text.Split("public const string FailedCode").Length.Should().Be(2);
    }

    /// <summary>
    /// GIVEN overloaded factories that declare different codes
    /// WHEN the generator runs
    /// THEN it MUST report <c>RESULTGEN004</c> instead of emitting colliding constants.
    /// </summary>
    [Fact]
    public void OverloadsWithDifferentCodes_ShouldReportResultGen004()
    {
        const string Source = """
            using System;
            using ResulTus;

            namespace Sample;

            [ResultErrors]
            public static partial class ConflictingErrors
            {
                [ErrorFactory("FIRST", ErrorType.Failure, "First")]
                public static partial Error Failed();

                [ErrorFactory("SECOND", ErrorType.Failure, "Second")]
                public static partial Error Failed(int id);
            }
            """;

        var run = GeneratorHarness.Run(Source);

        var diagnostic = run.Diagnostics.Should().ContainSingle(item => item.Id == "RESULTGEN004").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("FailedCode");
        run.Sources.Should().NotContain(source => source.HintName.EndsWith(".Codes.g.cs", StringComparison.Ordinal));
    }

    /// <summary>
    /// GIVEN two differently named factories that declare the same code
    /// WHEN the generator runs
    /// THEN it MUST report <c>RESULTGEN003</c> naming both factories and the code.
    /// </summary>
    [Fact]
    public void DuplicateCodeAcrossFactories_ShouldReportResultGen003()
    {
        const string Source = """
            using System;
            using ResulTus;

            namespace Sample;

            [ResultErrors]
            public static partial class DuplicateErrors
            {
                [ErrorFactory("DUPLICATED", ErrorType.Failure, "First")]
                public static partial Error First();

                [ErrorFactory("DUPLICATED", ErrorType.Validation, "Second")]
                public static partial Error Second();
            }
            """;

        var run = GeneratorHarness.Run(Source);

        var diagnostic = run.Diagnostics.Should().ContainSingle(item => item.Id == "RESULTGEN003").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        var message = diagnostic.GetMessage();
        message.Should().Contain("DUPLICATED");
        message.Should().Contain("First");
        message.Should().Contain("Second");
        run.Sources.Should().NotContain(source => source.HintName.EndsWith(".Codes.g.cs", StringComparison.Ordinal));
    }

    /// <summary>
    /// GIVEN a factory whose message template names a placeholder that is not a parameter
    /// WHEN the generator runs
    /// THEN it MUST report <c>RESULTGEN002</c> naming the placeholder.
    /// </summary>
    [Fact]
    public void UnknownPlaceholder_ShouldReportResultGen002()
    {
        const string Source = """
            using System;
            using ResulTus;

            namespace Sample;

            [ResultErrors]
            public static partial class TemplateErrors
            {
                [ErrorFactory("BAD_TEMPLATE", ErrorType.Failure, "User {missing} failed")]
                public static partial Error Failed(Guid id);
            }
            """;

        var run = GeneratorHarness.Run(Source);

        var diagnostic = run.Diagnostics.Should().ContainSingle(item => item.Id == "RESULTGEN002").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("{missing}");
        diagnostic.GetMessage().Should().Contain("Failed");
    }

    /// <summary>
    /// GIVEN a factory whose template uses a format specifier, literal braces and a real parameter
    /// WHEN the generator runs
    /// THEN it MUST accept the template and keep generating the factory.
    /// </summary>
    [Fact]
    public void ValidTemplateWithFormatAndEscapedBraces_ShouldCompile()
    {
        const string Source = """
            using System;
            using ResulTus;

            namespace Sample;

            [ResultErrors]
            public static partial class FormatErrors
            {
                [ErrorFactory("FORMATTED", ErrorType.Failure, "{{literal}} {code:000}")]
                public static partial Error Failed(int code);
            }
            """;

        var run = GeneratorHarness.Run(Source);

        run.ShouldCompile();
        var error = run.InvokeError("Sample.FormatErrors", "Failed", 7);
        error.Code.Should().Be("FORMATTED");
        error.Message.Should().Be("{literal} 007");
    }

    /// <summary>
    /// GIVEN a factory whose template has an unmatched closing brace
    /// WHEN the generator runs
    /// THEN it MUST report <c>RESULTGEN002</c> instead of emitting invalid interpolated text.
    /// </summary>
    [Fact]
    public void UnmatchedClosingBrace_ShouldReportResultGen002()
    {
        const string Source = """
            using System;
            using ResulTus;

            namespace Sample;

            [ResultErrors]
            public static partial class BraceErrors
            {
                [ErrorFactory("BRACE", ErrorType.Failure, "Broken } brace")]
                public static partial Error Failed();
            }
            """;

        var run = GeneratorHarness.Run(Source);

        run.Diagnostics.Should().ContainSingle(item => item.Id == "RESULTGEN002")
            .Subject.GetMessage().Should().Contain("Failed");
    }
}
