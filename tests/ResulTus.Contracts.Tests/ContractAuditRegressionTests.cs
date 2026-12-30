// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts.Tests;

/// <summary>Regression coverage for inherited rules, unordered range values and asynchronous cancellation.</summary>
public class ContractAuditRegressionTests
{
    /// <summary>GIVEN floating-point ranges WHEN values are unordered or infinite THEN only values within the inclusive interval pass.</summary>
    [Fact]
    public void FloatingPointRange_ShouldRejectNaNAndPreserveInclusiveBounds()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;

            [Contract]
            public sealed class Form
            {
                [ContractRange(0, 100)] public double Double { get; set; }
                [ContractRange(0, 100)] public float Single { get; set; }
                [ContractRange(0, 100)] public double? NullableDouble { get; set; }
                [ContractRange(0, 100)] public float? NullableSingle { get; set; }
            }

            public static class Probe
            {
                public static bool Invalid(double value)
                    => FormValidator.Instance.Validate(new Form
                    {
                        Double = value, Single = (float)value,
                        NullableDouble = value, NullableSingle = (float)value,
                    }).TryGetError(out var errors) && errors!.Issues.Count == 4;

                public static bool Valid(double value)
                    => FormValidator.Instance.Validate(new Form
                    {
                        Double = value, Single = (float)value,
                        NullableDouble = null, NullableSingle = 100,
                    }).IsSuccess;
            }
            """;

        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        foreach (var value in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -1, 101 })
        {
            ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Invalid", value).Should().Be(true);
        }

        foreach (var value in new[] { 0.0, 50.0, 100.0 })
        {
            ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Valid", value).Should().Be(true);
        }
    }

    /// <summary>GIVEN accessible base properties WHEN a derived contract is validated THEN inherited built-in, nested and comparison rules all apply.</summary>
    [Fact]
    public void InheritedProperties_ShouldValidateBaseRulesInOrdinalOrder()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;

            [Contract]
            public sealed class Child
            {
                [ContractRequired] public string? Name { get; set; }
            }

            public class Base
            {
                [ContractRequired] public string? Name { get; set; }
                [ContractRange(0, 100)] internal int? Score { get; set; }
                public Child? Nested { get; set; }
                public int Lower { get; set; }
                [ContractCompare(nameof(Lower), ContractComparison.GreaterThanOrEqual)]
                public int Upper { get; set; }
            }

            [Contract]
            public sealed class Derived : Base
            {
                [ContractCompare(nameof(Lower), ContractComparison.GreaterThanOrEqual)]
                public int Ceiling { get; set; }
            }

            public static class Probe
            {
                public static string Invalid()
                    => __ContractProbe.Describe(DerivedValidator.Instance.Validate(new Derived
                    {
                        Score = -1, Nested = new Child(), Lower = 5, Upper = 4, Ceiling = 3,
                    }));

                public static bool Valid()
                    => DerivedValidator.Instance.Validate(new Derived
                    {
                        Name = "valid", Score = null, Nested = new Child { Name = "valid" },
                        Lower = 5, Upper = 5, Ceiling = 6,
                    }).IsSuccess;
            }
            """;

        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Invalid").Should().Be(
            "Ceiling:The value must be greater than or equal to 'Lower'.:Contract.Compare"
            + "|Name:A value is required.:Contract.Required|Nested.Name:A value is required.:Contract.Required"
            + "|Score:The value must be between 0 and 100.:Contract.Range"
            + "|Upper:The value must be greater than or equal to 'Lower'.:Contract.Compare");
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Valid").Should().Be(true);
    }

    /// <summary>GIVEN a generic base with an annotated member WHEN its concrete derived contract is validated THEN the base member is still validated.</summary>
    [Fact]
    public void InheritedRequiredProperty_ShouldNotSilentlyPass()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;

            public class Base<T> where T : class?
            {
                [ContractRequired] public T? Name { get; set; }
            }

            [Contract] public sealed class Derived : Base<string?> { }

            public static class Probe
            {
                public static bool Invalid()
                    => DerivedValidator.Instance.Validate(new Derived()).IsFailure;

                public static bool Valid()
                    => DerivedValidator.Instance.Validate(new Derived { Name = "ok" }).IsSuccess;
            }
            """;

        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Invalid").Should().Be(true);
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Valid").Should().Be(true);
        run.Compilation.GetDiagnostics(TestContext.Current.CancellationToken)
            .Should().NotContain(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Warning
                && diagnostic.Location.SourceTree != null
                && diagnostic.Location.SourceTree.FilePath.EndsWith("DerivedValidator.g.cs", StringComparison.Ordinal));
    }

    /// <summary>GIVEN an override WHEN rules are redeclared THEN the nearest rule of each kind wins and the getter is read only once.</summary>
    [Fact]
    public void Overrides_ShouldKeepUnredeclaredRulesAndReadOneSlot()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;

            public class Base
            {
                [ContractRequired(Code = "BASE_REQUIRED")]
                [ContractMinLength(2)]
                public virtual string? Name { get; set; }
                [ContractRequired]
                public virtual string? Inherited { get; set; }
            }

            [Contract]
            public sealed class Derived : Base
            {
                public int Reads { get; private set; }

                [ContractRequired(Code = "DERIVED_REQUIRED")]
                public override string? Name
                {
                    get { Reads++; return base.Name; }
                    set => base.Name = value;
                }

                public override string? Inherited { get; set; }
            }

            public static class Probe
            {
                public static string Run()
                {
                    var value = new Derived { Name = "" };
                    var result = DerivedValidator.Instance.Validate(value);
                    return __ContractProbe.Describe(result) + ":" + value.Reads;
                }
            }
            """;

        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Run").Should().Be(
            "Inherited:A value is required.:Contract.Required|Name:A value is required.:DERIVED_REQUIRED"
            + "|Name:The value must be at least 2 characters long.:Contract.MinLength:1");
    }

    /// <summary>GIVEN a hidden base slot WHEN the base declares validation THEN report a clear diagnostic instead of losing or duplicating the rule.</summary>
    [Fact]
    public void HiddenValidatedProperty_ShouldReportUnsupportedShape()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;

            public class Base { [ContractRequired] public string? Name { get; set; } }
            [Contract] public sealed class Derived : Base { public new string? Name { get; set; } }
            """;

        var run = ContractGeneratorHarness.Run(source);
        var diagnostic = run.Diagnostics.Should().ContainSingle(item => item.Id == "RESULTCONTRACT001").Subject;
        diagnostic.GetMessage().Should().Contain("hides the validated base property");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN inaccessible base rules WHEN generating a derived validator THEN report them rather than silently accepting invalid values.</summary>
    [Theory]
    [InlineData("protected string? Value { get; set; }")]
    [InlineData("private string? Value { get; set; }")]
    [InlineData("public string? Value { private get; set; }")]
    public void InaccessibleInheritedProperty_ShouldReportDiagnostic(string declaration)
    {
        var run = ContractGeneratorHarness.Run(
            "using ResulTus.Contracts; namespace Sample; public class Base { [ContractRequired] "
            + declaration + " } [Contract] public sealed class Derived : Base { }");

        var diagnostic = run.Diagnostics.Should().ContainSingle(item => item.Id == "RESULTCONTRACT007").Subject;
        diagnostic.GetMessage().Should().Contain("Value");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>GIVEN a base compare rule WHEN an unvalidated peer is hidden by the derived class THEN resolve the original peer in the rule's declaring type.</summary>
    [Fact]
    public void InheritedCompare_ShouldReadOriginalPeerSlot()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;

            public class Base
            {
                public int Lower { get; set; }
                [ContractCompare(nameof(Lower), ContractComparison.GreaterThanOrEqual)]
                public int Upper { get; set; }
            }

            [Contract]
            public sealed class Derived : Base
            {
                public new int Lower { get; set; }
            }

            public static class Probe
            {
                public static bool Invalid()
                {
                    var value = new Derived { Lower = 0, Upper = 1 };
                    ((Base)value).Lower = 2;
                    return DerivedValidator.Instance.Validate(value).IsFailure;
                }
            }
            """;

        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        ContractGeneratorHarness.Invoke(run.Emit(), "Sample.Probe", "Invalid").Should().Be(true);
    }

    /// <summary>GIVEN a DI async rule declared on a base type WHEN validating its derived contract THEN the generated validator retains async and injection requirements.</summary>
    [Fact]
    public void InheritedAsyncRule_ShouldKeepConstructorInjection()
    {
        const string source = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus.Contracts;
            namespace Sample;

            public sealed class Rule : IAsyncContractRule<int>
            {
                public ValueTask<ContractRuleOutcome> TryValidateAsync(int value, CancellationToken token)
                    => new(value > 0 ? ContractRuleOutcome.Valid : ContractRuleOutcome.Invalid("positive required"));
            }

            public class Base
            {
                [ContractRule(typeof(Rule), Inject = true)]
                public int Value { get; set; }
            }

            [Contract] public sealed class Derived : Base { }

            public static class Probe
            {
                public static string Run()
                    => __ContractProbe.Describe(new DerivedValidator(new Rule()).ValidateAsync(
                        new Derived(), CancellationToken.None).GetAwaiter().GetResult());
            }
            """;

        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("IContractAsyncValidator<global::Sample.Derived>")
            .And.Contain("public DerivedValidator(global::Sample.Rule rule0)")
            .And.NotContain("Instance = new DerivedValidator()");
        ContractGeneratorHarness.Invoke(run.Emit(), "Sample.Probe", "Run")
            .Should().Be("Value:positive required:Contract.Rule");
    }

    /// <summary>GIVEN a metadata reference with base rules WHEN compiling another assembly THEN generated validators retain its accessible properties and nested async shape.</summary>
    [Fact]
    public void ReferencedContracts_ShouldRetainInheritedRulesAndAsyncComposition()
    {
        const string library = """
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus.Contracts;
            namespace External;

            public class Base
            {
                [ContractRequired] public string? Name { get; set; }
            }

            public sealed class Rule : IAsyncContractRule<int>
            {
                public ValueTask<ContractRuleOutcome> TryValidateAsync(int value, CancellationToken token)
                    => new(value > 0 ? ContractRuleOutcome.Valid : ContractRuleOutcome.Invalid("positive required"));
            }

            [Contract]
            public sealed class Child : Base
            {
                [ContractRule(typeof(Rule))]
                public int Value { get; set; }
            }
            """;

        var external = ContractGeneratorHarness.Run(library);
        external.Diagnostics.Should().BeEmpty();
        external.ShouldCompile();
        using var stream = new MemoryStream();
        var emit = external.Compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        emit.Success.Should().BeTrue();
        var image = stream.ToArray();
        ContractGeneratorHarness.LoadDynamic(external.Compilation.AssemblyName!, image);
        var reference = Microsoft.CodeAnalysis.MetadataReference.CreateFromImage(image);

        const string source = """
            using System.Threading;
            using ResulTus.Contracts;
            namespace Sample;

            [Contract] public sealed class Derived : External.Base { }
            [Contract] public sealed class Parent { public External.Child? Child { get; set; } }

            public static class Probe
            {
                public static bool InvalidBase()
                    => DerivedValidator.Instance.Validate(new Derived()).IsFailure;

                public static string InvalidNested()
                    => __ContractProbe.Describe(ParentValidator.Instance.ValidateAsync(new Parent
                    {
                        Child = new External.Child(),
                    }, CancellationToken.None).GetAwaiter().GetResult());
            }
            """;

        var run = ContractGeneratorHarness.Run(source, reference);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "InvalidBase").Should().Be(true);
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "InvalidNested").Should().Be(
            "Child.Name:A value is required.:Contract.Required|Child.Value:positive required:Contract.Rule");
    }

    /// <summary>GIVEN an inherited injected rule WHEN its contract is nested THEN explicit child composition retains the inherited rule.</summary>
    [Fact]
    public void InheritedInjectedNestedRule_ShouldUseExplicitChildDependency()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;

            public sealed class Rule : IContractRule<int>
            {
                public bool TryValidate(int value, out string? message)
                {
                    message = null;
                    return value > 0;
                }
            }

            public class Base
            {
                [ContractRule(typeof(Rule), Inject = true)] public int Value { get; set; }
            }
            [Contract] public sealed class Child : Base { }
            [Contract] public sealed class Parent { public Child? Child { get; set; } }
            public static class Probe
            {
                public static string Check(int value) => __ContractProbe.Describe(
                    new ParentValidator(new ChildValidator(new Rule())).Validate(new Parent { Child = new Child { Value = value } }));
            }
            """;

        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Check", 1).Should().Be("ok");
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Check", 0).Should().Be("Child.Value:The value is invalid.:Contract.Rule");
    }

    /// <summary>GIVEN a synchronous callback in an async contract WHEN it cancels THEN later async rules are not invoked.</summary>
    [Fact]
    public void AsyncValidator_ShouldStopAfterCancellationInSynchronousRule()
    {
        const string source = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus.Contracts;
            namespace Sample;

            public sealed class SyncRule(CancellationTokenSource source) : IContractRule<int>
            {
                public bool TryValidate(int value, out string? message)
                {
                    message = "canceled";
                    source.Cancel();
                    return false;
                }
            }

            public sealed class AsyncRule : IAsyncContractRule<int>
            {
                public int Calls { get; private set; }

                public ValueTask<ContractRuleOutcome> TryValidateAsync(int value, CancellationToken token)
                {
                    Calls++;
                    return new(ContractRuleOutcome.Valid);
                }
            }

            [Contract]
            public sealed class Form
            {
                [ContractRule(typeof(SyncRule), Inject = true)] public int A { get; set; }
                [ContractRule(typeof(AsyncRule), Inject = true)] public int Z { get; set; }
            }

            public static class Probe
            {
                public static bool Run()
                {
                    using var source = new CancellationTokenSource();
                    var async = new AsyncRule();
                    try
                    {
                        new FormValidator(new SyncRule(source), async).ValidateAsync(new Form(), source.Token)
                            .GetAwaiter().GetResult();
                        return false;
                    }
                    catch (OperationCanceledException exception)
                    {
                        return exception.CancellationToken == source.Token && async.Calls == 0;
                    }
                }
            }
            """;

        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        ContractGeneratorHarness.Invoke(run.Emit(), "Sample.Probe", "Run").Should().Be(true);
    }

    /// <summary>GIVEN a non-cooperative async rule WHEN the token is already canceled or canceled by the rule THEN the generated validator propagates it.</summary>
    [Theory]
    [InlineData(true, false, "canceled:0:True")]
    [InlineData(false, true, "canceled:1:True")]
    [InlineData(false, false, "ok:1")]
    public void AsyncValidator_ShouldHonorCancellationAtBothBoundaries(
        bool cancelBefore, bool cancelInside, string expected)
    {
        const string source = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus.Contracts;
            namespace Sample;

            public sealed class Rule(CancellationTokenSource source, bool cancelInside) : IAsyncContractRule<int>
            {
                public int Calls { get; private set; }

                public ValueTask<ContractRuleOutcome> TryValidateAsync(int value, CancellationToken cancellationToken)
                {
                    Calls++;
                    if (cancelInside) source.Cancel();
                    return new(ContractRuleOutcome.Valid);
                }
            }

            [Contract]
            public sealed class Form
            {
                [ContractRule(typeof(Rule), Inject = true)]
                public int Value { get; set; }
            }

            public static class Probe
            {
                public static string Run(bool cancelBefore, bool cancelInside)
                {
                    using var source = new CancellationTokenSource();
                    if (cancelBefore) source.Cancel();
                    var rule = new Rule(source, cancelInside);
                    try
                    {
                        var result = new FormValidator(rule).ValidateAsync(new Form(), source.Token)
                            .GetAwaiter().GetResult();
                        return __ContractProbe.Describe(result) + ":" + rule.Calls;
                    }
                    catch (OperationCanceledException exception)
                    {
                        return "canceled:" + rule.Calls + ":" + (exception.CancellationToken == source.Token);
                    }
                }
            }
            """;

        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Run", cancelBefore, cancelInside)
            .Should().Be(expected);
    }
}
