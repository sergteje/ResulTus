// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises generated validators for nested contract declarations.</summary>
public sealed class NestedContractGeneratorTests
{
    /// <summary>Nested non-generic contracts compose through properties and collections with stable paths.</summary>
    [Fact]
    public void GivenNestedContracts_WhenParentIsValidated_ThenIssuesRetainPrefixesAndOrder()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;

            public static partial class Forms
            {
                [Contract]
                public sealed record Address
                {
                    [ContractRequired] public string? City { get; set; }
                }

                [Contract]
                public sealed class Order
                {
                    public Address? Billing { get; set; }
                    public Address?[] Lines { get; set; } = [];
                }
            }

            public static class Probe
            {
                public static string Invalid() => __ContractProbe.Describe(Forms.OrderValidator.Instance.Validate(
                    new Forms.Order { Billing = new(), Lines = [null, new(), new() { City = "ok" }] }));
                public static string Valid() => __ContractProbe.Describe(Forms.OrderValidator.Instance.Validate(new Forms.Order()));
            }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.Sources.Should().HaveCount(2);
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Invalid").Should().Be(
            "Billing.City:A value is required.:Contract.Required|Lines[1].City:A value is required.:Contract.Required");
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Valid").Should().Be("ok");
    }

    /// <summary>All containing generic constraints, record/readonly shapes and escaped identifiers compile.</summary>
    [Fact]
    public void GivenGenericContainingRecords_WhenNestedValidatorIsClosed_ThenTypesAndRulesAreCorrect()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace @event;

            public partial class @namespace<T> where T : class
            {
                public readonly partial record struct @event<U> where U : unmanaged
                {
                    [Contract]
                    public sealed record @class<V> where V : T
                    {
                        [ContractRequired] public V? @namespace { get; set; }
                    }
                }
            }

            public static class Probe
            {
                public static string Invalid() => __ContractProbe.Describe(
                    @namespace<string>.@event<int>.classValidator<string>.Instance.Validate(
                        new @namespace<string>.@event<int>.@class<string>()));
                public static string Valid() => __ContractProbe.Describe(
                    @namespace<string>.@event<int>.classValidator<string>.Instance.Validate(
                        new @namespace<string>.@event<int>.@class<string> { @namespace = "ok" }));
            }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("partial class @namespace<T>").And.Contain("where T : class")
            .And.Contain("readonly partial record struct @event<U>").And.Contain("where U : unmanaged")
            .And.Contain("where V : T");
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "event.Probe", "Invalid").Should()
            .Be("namespace:A value is required.:Contract.Required");
        ContractGeneratorHarness.Invoke(assembly, "event.Probe", "Valid").Should().Be("ok");
    }

    /// <summary>Sibling names in different container and contract arities have distinct stable hints.</summary>
    [Fact]
    public void GivenRepeatedNames_WhenGenerated_ThenCompleteIdentityKeepsHintsDistinct()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;
            public partial class Outer
            {
                [Contract] public class Form { }
                [Contract] public class Form<T> { }
            }
            public partial class Outer<T>
            {
                [Contract] public class Form { }
                [Contract] public class Form<U> { }
            }
            public partial class Other
            {
                [Contract] public class Form { }
            }
            [Contract] public class Form { }
            """;
        var (first, second, reasons) = ContractGeneratorHarness.RunAfterUnrelatedEdit(source);
        first.Diagnostics.Should().BeEmpty();
        second.Diagnostics.Should().BeEmpty();
        first.ShouldCompile();
        second.ShouldCompile();
        first.Sources.Select(x => x.HintName).Should().BeEquivalentTo(
            "nested/namespace.Sample/Outer/FormValidator.g.cs",
            "nested/namespace.Sample/Outer/FormValidator.arity1.g.cs",
            "nested/namespace.Sample/Outer.arity1/FormValidator.g.cs",
            "nested/namespace.Sample/Outer.arity1/FormValidator.arity1.g.cs",
            "nested/namespace.Sample/Other/FormValidator.g.cs",
            "Sample.FormValidator.g.cs");
        first.Sources.Select(x => (x.HintName, x.Text)).Should().BeEquivalentTo(second.Sources.Select(x => (x.HintName, x.Text)));
        reasons.Should().NotBeEmpty().And.OnlyContain(reason =>
            reason == IncrementalStepRunReason.Cached || reason == IncrementalStepRunReason.Unchanged);
    }

    /// <summary>Accessible nested shapes retain visibility without leaking public API from internal contracts.</summary>
    [Fact]
    public void GivenInternalAndProtectedInternalContracts_WhenGenerated_ThenVisibilityIsPreserved()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;
            public partial class Outer
            {
                [Contract] internal class Internal { }
                [Contract] protected internal class ProtectedInternal { }
            }
            public static class Probe
            {
                public static string Check() => __ContractProbe.Describe(Outer.InternalValidator.Instance.Validate(new Outer.Internal()))
                    + __ContractProbe.Describe(Outer.ProtectedInternalValidator.Instance.Validate(new Outer.ProtectedInternal()));
            }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("internal sealed class InternalValidator")
            .And.Contain("protected internal sealed class ProtectedInternalValidator");
        ContractGeneratorHarness.Invoke(run.Emit(), "Sample.Probe", "Check").Should().Be("okok");
    }

    /// <summary>Generated names collide only in the owning scope and matching arity.</summary>
    [Theory]
    [InlineData("public partial class Outer { [Contract] public class Form { } public class FormValidator { } }")]
    [InlineData("public partial class Outer<T> { [Contract] public class Form<U> { } public class FormValidator<U> { } }")]
    [InlineData("public partial class Outer { [Contract] public class Form { } public int FormValidator { get; set; } }")]
    [InlineData("public partial class FormValidator { [Contract] public class Form { } }")]
    public void GivenNestedNameCollision_WhenGenerated_ThenExistingDiagnosticIsReported(string declaration)
    {
        var run = ContractGeneratorHarness.Run("using ResulTus.Contracts;\nnamespace Sample;\n" + declaration);
        run.Diagnostics.Should().ContainSingle(x => x.Id == "RESULTCONTRACT006");
        run.Sources.Should().BeEmpty();
    }

    /// <summary>A type in a generic containing scope is still validated directly, not silently composed.</summary>
    [Fact]
    public void GivenGenericScopedChild_WhenParentIsGenerated_ThenCompositionRemainsExplicit()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;
            public partial class Outer<T>
            {
                [Contract] public class Form { }
            }
            [Contract] public class Parent { public Outer<int>.Form? Child { get; set; } }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().ContainSingle(x => x.Id == "RESULTCONTRACT001");
        run.Sources.Should().ContainSingle(x => x.HintName == "nested/namespace.Sample/Outer.arity1/FormValidator.g.cs");
    }

    /// <summary>Nested async validation forwards cancellation and never converts it into an issue.</summary>
    [Fact]
    public void GivenNestedAsyncContract_WhenCancelled_ThenOriginalCancellationPropagates()
    {
        const string source = """
            using ResulTus.Contracts;
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            namespace Sample;
            public partial class Outer
            {
                public sealed class TextRule : IAsyncContractRule<string>
                {
                    public async ValueTask<ContractRuleOutcome> TryValidateAsync(string value, CancellationToken token)
                    {
                        await Task.Yield();
                        token.ThrowIfCancellationRequested();
                        return ContractRuleOutcome.Invalid("bad text");
                    }
                }

                [Contract] public sealed class Child
                {
                    [ContractRule(typeof(TextRule))] public string Text { get; set; } = "";
                }
                [Contract] public sealed class Parent { public Child? Inner { get; set; } }
            }
            public static class Probe
            {
                public static string Invalid() => __ContractProbe.Describe(
                    Outer.ParentValidator.Instance.ValidateAsync(new Outer.Parent { Inner = new() }, CancellationToken.None).GetAwaiter().GetResult());
                public static string Cancelled()
                {
                    using var source = new CancellationTokenSource();
                    source.Cancel();
                    try
                    {
                        Outer.ParentValidator.Instance.ValidateAsync(new Outer.Parent { Inner = new() }, source.Token).GetAwaiter().GetResult();
                        return "not cancelled";
                    }
                    catch (OperationCanceledException ex) when (ex.CancellationToken == source.Token)
                    {
                        return "cancelled";
                    }
                }
            }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        var assembly = run.Emit();
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Invalid").Should().Be("Inner.Text:bad text:Contract.Rule");
        ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", "Cancelled").Should().Be("cancelled");
    }
}
