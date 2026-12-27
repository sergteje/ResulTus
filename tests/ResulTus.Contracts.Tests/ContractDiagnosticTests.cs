// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;

namespace ResulTus.Contracts.Tests;

/// <summary>The generator's compile-time diagnostics for invalid contract declarations.</summary>
public class ContractDiagnosticTests
{
    private const string Using = "using ResulTus.Contracts;\nnamespace Sample;\n";

    /// <summary>GIVEN static, nested, ref-like or file-local contracts THEN RESULTCONTRACT001 is reported.</summary>
    [Theory]
    [InlineData("[Contract] public static class Bad { }")]
    [InlineData("[Contract] public ref struct StackOnly { }")]
    [InlineData("[Contract] public class Box<T> where T : allows ref struct { }")]
    [InlineData("[Contract] public class Box<Validate> { }")]
    [InlineData("public class Outer { [Contract] public class Inner { } }")]
    [InlineData("public partial class Outer { [Contract] private class Inner { } }")]
    [InlineData("public partial class Outer { [Contract] protected class Inner { } }")]
    [InlineData("public partial class Outer { public class Middle { [Contract] public class Inner { } } }")]
    [InlineData("public partial class Outer { private partial class Middle { [Contract] public class Inner { } } }")]
    [InlineData("file partial class Outer { [Contract] public class Inner { } }")]
    [InlineData("public ref partial struct Outer { [Contract] public class Inner { } }")]
    [InlineData("public partial class Outer<Validate> { [Contract] public class Inner { } }")]
    [InlineData("[Contract] file class Local { }")]
    public void UnsupportedContractShape_ShouldReportResultContract001(string declaration)
    {
        var run = ContractGeneratorHarness.Run(Using + declaration);

        AssertDiagnostic(run, "RESULTCONTRACT001");
    }

    /// <summary>GIVEN invalid length rules THEN RESULTCONTRACT002 is reported.</summary>
    [Theory]
    [InlineData("[Contract] public sealed class Bad { [ContractMinLength(1)] public int Value { get; set; } }")]
    [InlineData("[Contract] public sealed class Bad { [ContractMaxLength(1)] public System.Collections.Generic.IEnumerable<int>? Value { get; set; } }")]
    [InlineData("[Contract] public sealed class Bad { [ContractMinLength(-1)] public string? Value { get; set; } }")]
    [InlineData("[Contract] public sealed class Bad { [ContractMinLength(3)] [ContractMaxLength(2)] public string? Value { get; set; } }")]
    public void InvalidLengthRules_ShouldReportResultContract002(string declaration)
    {
        var run = ContractGeneratorHarness.Run(Using + declaration);

        AssertDiagnostic(run, "RESULTCONTRACT002");
    }

    /// <summary>GIVEN invalid range rules THEN RESULTCONTRACT003 is reported.</summary>
    [Theory]
    [InlineData("[Contract] public sealed class Bad { [ContractRange(1, 2)] public string? Value { get; set; } }")]
    [InlineData("[Contract] public sealed class Bad { [ContractRange(5, 4)] public int Value { get; set; } }")]
    [InlineData("[Contract] public sealed class Bad { [ContractRange(-1, 5)] public byte Value { get; set; } }")]
    [InlineData("[Contract] public sealed class Bad { [ContractRange(0, 300)] public byte Value { get; set; } }")]
    public void InvalidRangeRules_ShouldReportResultContract003(string declaration)
    {
        var run = ContractGeneratorHarness.Run(Using + declaration);

        AssertDiagnostic(run, "RESULTCONTRACT003");
    }

    /// <summary>GIVEN invalid compare rules THEN RESULTCONTRACT004 is reported.</summary>
    [Theory]
    [InlineData("[Contract] public sealed class Bad { [ContractCompare(\"Missing\")] public string? Value { get; set; } }")]
    [InlineData("[Contract] public sealed class Bad { [ContractCompare(nameof(Value))] public string? Value { get; set; } }")]
    [InlineData("[Contract] public sealed class Bad { [ContractCompare(nameof(Other))] public string? Value { get; set; } public int Other { get; set; } }")]
    [InlineData("[Contract] public sealed class Bad { [ContractCompare(nameof(Other))] public string? Value { get; set; } private string? Other { get; set; } }")]
    [InlineData("public sealed class Plain { } [Contract] public sealed class Bad { [ContractCompare(nameof(Other), ContractComparison.LessThan)] public Plain? Value { get; set; } public Plain? Other { get; set; } }")]
    public void InvalidCompareRules_ShouldReportResultContract004(string declaration)
    {
        var run = ContractGeneratorHarness.Run(Using + declaration);

        AssertDiagnostic(run, "RESULTCONTRACT004");
    }

    /// <summary>GIVEN invalid rule types THEN RESULTCONTRACT005 is reported.</summary>
    [Theory]
    [InlineData("public sealed class NotARule { } [Contract] public sealed class Bad { [ContractRule(typeof(NotARule))] public string? Value { get; set; } }")]
    [InlineData("public abstract class BaseRule : IContractRule<string> { public abstract bool TryValidate(string value, out string? errorMessage); } [Contract] public sealed class Bad { [ContractRule(typeof(BaseRule))] public string? Value { get; set; } }")]
    [InlineData("public sealed class NoCtorRule : IContractRule<string> { public NoCtorRule(int value) { _ = value; } public bool TryValidate(string value, out string? errorMessage) { errorMessage = null; return true; } } [Contract] public sealed class Bad { [ContractRule(typeof(NoCtorRule))] public string? Value { get; set; } }")]
    public void InvalidRuleTypes_ShouldReportResultContract005(string declaration)
    {
        var run = ContractGeneratorHarness.Run(Using + declaration);

        AssertDiagnostic(run, "RESULTCONTRACT005");
    }

    /// <summary>GIVEN an existing type named &lt;Type&gt;Validator THEN RESULTCONTRACT006 is reported.</summary>
    [Fact]
    public void ValidatorNameCollision_ShouldReportResultContract006()
    {
        const string source = Using + "[Contract] public sealed class User { } public sealed class UserValidator { }";

        var run = ContractGeneratorHarness.Run(source);

        AssertDiagnostic(run, "RESULTCONTRACT006", "Sample.UserValidator");
    }

    /// <summary>GIVEN a validation attribute on a private property THEN RESULTCONTRACT007 is reported.</summary>
    [Fact]
    public void InaccessibleProperty_ShouldReportResultContract007()
    {
        const string source = Using
            + "[Contract] public sealed class Hidden { [ContractRequired] private string? Value { get; set; } }";

        var run = ContractGeneratorHarness.Run(source);

        AssertDiagnostic(run, "RESULTCONTRACT007", "Value");
    }

    /// <summary>GIVEN a private property without attributes THEN it is ignored without a diagnostic.</summary>
    [Fact]
    public void PrivateUnannotatedProperty_ShouldBeIgnored()
    {
        const string source = Using
            + "[Contract] public sealed class Hidden { private int Value { get; set; } [ContractRequired] public string? Name { get; set; } }";

        var run = ContractGeneratorHarness.Run(source);

        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
    }

    /// <summary>GIVEN two independent invalid rules THEN both diagnostics are reported and nothing is emitted.</summary>
    [Fact]
    public void MultipleInvalidRules_ShouldReportEveryDiagnostic()
    {
        const string source = Using
            + "[Contract] public sealed class Broken { [ContractMinLength(1)] public int Count { get; set; } [ContractRange(1, 2)] public string? Name { get; set; } }";

        var run = ContractGeneratorHarness.Run(source);

        run.Diagnostics.Select(d => d.Id).Should().Contain(["RESULTCONTRACT002", "RESULTCONTRACT003"]);
        run.Sources.Should().BeEmpty();
    }

    private static void AssertDiagnostic(GeneratorRun run, string id, string? fragment = null)
    {
        var diagnostic = run.Diagnostics.Should().Contain(d => d.Id == id).Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        if (fragment is not null)
        {
            diagnostic.GetMessage().Should().Contain(fragment);
        }

        run.Sources.Should().BeEmpty();
    }
}
