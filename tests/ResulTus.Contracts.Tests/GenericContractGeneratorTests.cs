// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises the generator for top-level generic declarations and their closed validators.</summary>
public sealed class GenericContractGeneratorTests
{
    /// <summary>A single generic definition produces a closed validator for each caller-selected type.</summary>
    [Fact]
    public void GivenGenericContract_WhenTwoInstantiationsValidate_ThenRulesUseTheirDeclaredTypes()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;

            public class Base<T>
            {
                [ContractRequired]
                public T? Value { get; set; }
            }

            [Contract]
            public sealed class Box<T> : Base<T>
            {
                [ContractCompare(nameof(Value))]
                public T? Other { get; set; }
            }

            public static class Probe
            {
                public static string CheckNull() =>
                    __ContractProbe.Describe(BoxValidator<string>.Instance.Validate(new Box<string>()));

                public static string CheckDifferent() =>
                    __ContractProbe.Describe(BoxValidator<int>.Instance.Validate(new Box<int> { Value = 1, Other = 2 }));

                public static string CheckEqual() =>
                    __ContractProbe.Describe(BoxValidator<int>.Instance.Validate(new Box<int>()));
            }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.Sources.Should().ContainSingle();
        run.Sources[0].HintName.Should().Be("Sample.BoxValidator.arity1.g.cs");
        run.Text.Should().Contain("BoxValidator<T>").And.Contain("IContractValidator<global::Sample.Box<T>>");
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "CheckNull")
            .Should().Be("Value:A value is required.:Contract.Required");
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "CheckDifferent")
            .Should().Be("Other:The value must be equal to 'Value'.:Contract.Compare");
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "CheckEqual").Should().Be("ok");
    }

    /// <summary>Generic constraints are retained in legal C# order, with dependent and nullable constraints.</summary>
    [Fact]
    public void GivenConstrainedGenericContract_WhenGenerated_ThenConstraintsCompileAndApply()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;

            public class Parent { }
            public sealed class Child : Parent { }

            [Contract]
            public sealed record Pair<T, U, V, W, X>
                where T : class?
                where U : Parent, new()
                where V : unmanaged
                where W : notnull, System.IComparable<W>
                where X : T
            {
                [ContractCompare(nameof(High), ContractComparison.LessThanOrEqual)]
                public W Low { get; set; } = default!;

                public W High { get; set; } = default!;
            }

            [Contract]
            public readonly record struct ValueBox<T>(T Value) where T : struct;

            public static class Probe
            {
                public static string Check() =>
                    __ContractProbe.Describe(PairValidator<Parent, Child, int, int, Child>.Instance.Validate(
                        new Pair<Parent, Child, int, int, Child> { Low = 10, High = 2 }));
                public static string CheckStruct() =>
                    __ContractProbe.Describe(ValueBoxValidator<int>.Instance.Validate(new ValueBox<int>(1)));
            }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("where T : class?").And.Contain("where U : global::Sample.Parent, new()")
            .And.Contain("where V : unmanaged").And.Contain("where W : notnull, global::System.IComparable<W>")
            .And.Contain("where X : T").And.Contain("where T : struct");
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Check").Should()
            .Be("Low:The value must be less than or equal to 'High'.:Contract.Compare");
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "CheckStruct").Should().Be("ok");
    }

    /// <summary>Validator type arity and hint names distinguish overloads and remain deterministic.</summary>
    [Fact]
    public void GivenSameNamedContractsAtDifferentArities_WhenGeneratedTwice_ThenAllHintsAreDistinct()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;
            [Contract] public sealed class Box { }
            [Contract] public sealed class Box<T> { }
            [Contract] public sealed class Box<T, U> { }
            """;
        var first = ContractGeneratorHarness.Run(source);
        var second = ContractGeneratorHarness.Run(source);
        first.Diagnostics.Should().BeEmpty();
        first.ShouldCompile();
        first.Sources.Select(x => x.HintName).Should().BeEquivalentTo(
            "Sample.BoxValidator.g.cs", "Sample.BoxValidator.arity1.g.cs", "Sample.BoxValidator.arity2.g.cs");
        first.Sources.Select(x => (x.HintName, x.Text)).Should().Equal(second.Sources.Select(x => (x.HintName, x.Text)));
    }

    /// <summary>A collision at the same generic arity receives the existing generator diagnostic.</summary>
    [Fact]
    public void GivenExistingValidatorOfSameArity_WhenGenerated_ThenCollisionIsDiagnosed()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;
            [Contract] public sealed class Box<T> { }
            public sealed class BoxValidator<T> { }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().ContainSingle(x => x.Id == "RESULTCONTRACT006");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>The compiler enforces the emitted constraints at the consumer call site.</summary>
    [Fact]
    public void GivenInvalidClosedType_WhenConsumerCompiles_ThenConstraintViolationIsReported()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;
            [Contract] public sealed class Box<T> where T : struct { }
            public static class Probe
            {
                public static object Create() => BoxValidator<string>.Instance;
            }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.Sources.Should().ContainSingle();
        run.OutputErrors.Should().ContainSingle(x => x.Id == "CS0453");
    }

    /// <summary>Unsupported rules on type parameters are diagnosed rather than causing generated compiler errors.</summary>
    [Fact]
    public void GivenUnconstrainedOrdering_WhenGenerated_ThenRuleDiagnosticPreventsInvalidSource()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;
            [Contract] public sealed class Box<T>
            {
                [ContractCompare(nameof(Other), ContractComparison.LessThan)]
                public T? Value { get; set; }
                public T? Other { get; set; }
            }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().ContainSingle(x => x.Id == "RESULTCONTRACT004");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>A generic validator retains asynchronous rules and observes its cancellation token.</summary>
    [Fact]
    public void GivenGenericAsyncContract_WhenValidated_ThenRuleAndCancellationArePreserved()
    {
        const string source = """
            using ResulTus.Contracts;
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            namespace Sample;

            public sealed class TextRule : IAsyncContractRule<string>
            {
                public async ValueTask<ContractRuleOutcome> TryValidateAsync(string value, CancellationToken token)
                {
                    await Task.Yield();
                    return ContractRuleOutcome.Invalid("bad text");
                }
            }

            [Contract] public sealed class Box<T>
            {
                [ContractRule(typeof(TextRule))]
                public string Text { get; set; } = "";
                public T? Data { get; set; }
            }

            public static class Probe
            {
                public static string Invalid() => __ContractProbe.Describe(
                    BoxValidator<int>.Instance.ValidateAsync(new Box<int>(), CancellationToken.None).GetAwaiter().GetResult());
                public static string Cancelled()
                {
                    using var source = new CancellationTokenSource();
                    source.Cancel();
                    try
                    {
                        BoxValidator<string>.Instance.ValidateAsync(new Box<string>(), source.Token).GetAwaiter().GetResult();
                        return "not cancelled";
                    }
                    catch (OperationCanceledException) { return "cancelled"; }
                }
            }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Invalid").Should().Be("Text:bad text:Contract.Rule");
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Cancelled").Should().Be("cancelled");
    }

    /// <summary>Generic child composition is diagnosed until its separate design is implemented.</summary>
    [Fact]
    public void GivenGenericChild_WhenGeneratingParent_ThenNoInvalidParentValidatorIsEmitted()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;
            [Contract] public sealed class Child<T> { [ContractRequired] public T? Value { get; set; } }
            [Contract] public sealed class Parent { public Child<string>? Child { get; set; } }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().ContainSingle(x => x.Id == "RESULTCONTRACT001");
        run.Sources.Should().ContainSingle(x => x.HintName == "Sample.ChildValidator.arity1.g.cs");
    }
}
