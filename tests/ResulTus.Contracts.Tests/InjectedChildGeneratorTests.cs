// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises explicit generated child dependencies and their scoped lifetime.</summary>
public sealed class InjectedChildGeneratorTests
{
    /// <summary>Concrete closed child symbols are deduplicated and rules share only the current DI scope.</summary>
    [Fact]
    public void GivenInjectedChildren_WhenResolvedInTwoScopes_ThenOrderAndLifetimeArePreserved()
    {
        const string source = """
            using System;
            using System.Linq;
            using System.Threading;
            using Microsoft.Extensions.DependencyInjection;
            using ResulTus.Contracts;
            namespace Sample;
            public sealed class ScopeTag
            {
                private static int next;
                public int Id { get; } = Interlocked.Increment(ref next);
                public int Calls { get; set; }
            }
            public sealed class ScopedRule(ScopeTag scope) : IContractRule<string>
            {
                public bool TryValidate(string value, out string? message)
                { message = scope.Id + ":" + ++scope.Calls; return false; }
            }
            [Contract] public sealed class Address
            {
                [ContractRule(typeof(ScopedRule), Inject = true, Code = "ADDRESS")]
                public string Name { get; set; } = "";
            }
            public partial class Outer<T> where T : class
            {
                [Contract] public sealed class Line<TTag> where TTag : struct
                {
                    [ContractRule(typeof(ScopedRule), Inject = true, Code = "LINE")]
                    public string Sku { get; set; } = "";
                }
            }
            [Contract] public sealed class Parent
            {
                public Address? Address { get; set; }
                public Address?[] Addresses { get; set; } = [];
                public Outer<string>.Line<int>?[] Lines { get; set; } = [];
                [ContractRule(typeof(ScopedRule), Inject = true, Code = "OWN")]
                public string Own { get; set; } = "";
            }
            public static class Probe
            {
                public static bool Check()
                {
                    var services = new ServiceCollection();
                    services.AddScoped<ScopeTag>();
                    services.AddScoped<ScopedRule>();
                    services.AddScoped<AddressValidator>();
                    services.AddScoped<Outer<string>.LineValidator<int>>();
                    services.AddScoped<ParentValidator>();
                    using var provider = services.BuildServiceProvider(new ServiceProviderOptions
                        { ValidateScopes = true, ValidateOnBuild = true });
                    using var first = provider.CreateScope();
                    using var second = provider.CreateScope();
                    var one = first.ServiceProvider.GetRequiredService<ParentValidator>();
                    var two = second.ServiceProvider.GetRequiredService<ParentValidator>();
                    var tag1 = first.ServiceProvider.GetRequiredService<ScopeTag>();
                    var tag2 = second.ServiceProvider.GetRequiredService<ScopeTag>();
                    // Explicit constructor shape: own existing rule followed by one validator
                    // per child type, even though Address is used twice.
                    _ = new ParentValidator(first.ServiceProvider.GetRequiredService<ScopedRule>(),
                        first.ServiceProvider.GetRequiredService<AddressValidator>(),
                        first.ServiceProvider.GetRequiredService<Outer<string>.LineValidator<int>>());
                    var model = new Parent { Address = new(), Addresses = [null, new()],
                        Lines = [new(), null] };
                    bool Validate(ParentValidator validator, ScopeTag tag)
                    {
                        var result = validator.Validate(model);
                        return result.TryGetError(out var errors) && errors is not null
                            && errors.Issues.Select(x => x.Field).SequenceEqual(
                                new[] { "Address.Name", "Addresses[1].Name", "Lines[0].Sku", "Own" })
                            && errors.Issues.Select(x => x.Code).SequenceEqual(
                                new[] { "ADDRESS", "ADDRESS", "LINE", "OWN" })
                            && errors.Issues.Select(x => x.Message).SequenceEqual(
                                Enumerable.Range(1, 4).Select(n => tag.Id + ":" + n))
                            && tag.Calls == 4;
                    }
                    return !ReferenceEquals(one, two) && tag1.Id != tag2.Id
                        && ReferenceEquals(one, first.ServiceProvider.GetRequiredService<ParentValidator>())
                        && Validate(one, tag1) && Validate(two, tag2);
                }
            }
            """;
        var run = ContractGeneratorHarness.Run(source,
            MetadataReference.CreateFromFile(typeof(ServiceCollection).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ServiceProvider).Assembly.Location));
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.Sources.Single(x => x.HintName == "Sample.ParentValidator.g.cs").Text
            .Should().NotContain("static readonly ParentValidator Instance");
        ContractGeneratorHarness.Invoke(run.Emit(), "Sample.Probe", "Check").Should().Be(true);
    }

    /// <summary>Transitive injected async child calls preserve cancellation and thrown exceptions.</summary>
    [Fact]
    public async Task GivenInjectedAsyncGrandchild_WhenCancelledOrThrowing_ThenOriginalBehaviorPropagates()
    {
        const string source = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using ResulTus.Contracts;
            namespace Sample;
            public sealed class AsyncRule(CancellationTokenSource cancellation) : IAsyncContractRule<string>
            {
                public ValueTask<ContractRuleOutcome> TryValidateAsync(string value, CancellationToken token)
                {
                    if (value == "throw") throw new InvalidOperationException("original");
                    cancellation.Cancel(); // Deliberately ignore the supplied token here.
                    return ValueTask.FromResult(ContractRuleOutcome.Invalid());
                }
            }
            [Contract] public sealed class Leaf
            {
                [ContractRule(typeof(AsyncRule), Inject = true)] public string Name { get; set; } = "";
            }
            [Contract] public sealed class Middle { public Leaf? Leaf { get; set; } }
            [Contract] public sealed class Parent { public Middle? Middle { get; set; } }
            public static class Probe
            {
                public static async Task<bool> Check()
                {
                    using var cancellation = new CancellationTokenSource();
                    var parent = new ParentValidator(new MiddleValidator(new LeafValidator(new AsyncRule(cancellation))));
                    try
                    {
                        await parent.ValidateAsync(new Parent { Middle = new() { Leaf = new() { Name = "throw" } } },
                            cancellation.Token);
                        return false;
                    }
                    catch (InvalidOperationException e) when (e.Message == "original") { }
                    try
                    {
                        await parent.ValidateAsync(new Parent { Middle = new() { Leaf = new() } },
                            cancellation.Token);
                        return false;
                    }
                    catch (OperationCanceledException e) when (e.CancellationToken == cancellation.Token) { }
                    try
                    {
                        await parent.ValidateAsync(new Parent(), cancellation.Token);
                        return false;
                    }
                    catch (OperationCanceledException e) when (e.CancellationToken == cancellation.Token) { }
                    return true;
                }
            }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        var result = (Task<bool>)ContractGeneratorHarness.Invoke(run.Emit(), "Sample.Probe", "Check")!;
        (await result).Should().BeTrue();
    }

    /// <summary>A public parent cannot expose an internal child validator parameter.</summary>
    [Fact]
    public void GivenInaccessibleConstructorDependency_WhenGenerated_ThenNoParentSourceIsEmitted()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;
            public sealed class Rule : IContractRule<string>
            {
                public bool TryValidate(string value, out string? message) { message = null; return true; }
            }
            [Contract] internal sealed class Child
            {
                [ContractRule(typeof(Rule), Inject = true)] public string Value { get; set; } = "";
            }
            [Contract] public sealed class Parent { internal Child? Child { get; set; } }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().ContainSingle(x => x.Id == "RESULTCONTRACT008");
        run.Sources.Should().ContainSingle(x => x.HintName == "Sample.ChildValidator.g.cs");
        run.ShouldCompile();
    }

    /// <summary>An unavailable injected rule constructor prevents both invalid child and parent output.</summary>
    [Fact]
    public void GivenUnresolvableRule_WhenGenerated_ThenDiagnosticsAreActionable()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;
            public sealed class Rule : IContractRule<string>
            {
                private Rule() { }
                public bool TryValidate(string value, out string? message) { message = null; return true; }
            }
            [Contract] public sealed class Child
            {
                [ContractRule(typeof(Rule), Inject = true)] public string Value { get; set; } = "";
            }
            [Contract] public sealed class Parent { public Child? Child { get; set; } }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().Contain(x => x.Id == "RESULTCONTRACT005")
            .And.Contain(x => x.Id == "RESULTCONTRACT008");
        run.Sources.Should().BeEmpty();
        run.ShouldCompile();
    }

    /// <summary>DI constructor cycles, including expanding generic identities, are diagnosed without invalid source.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GivenCycle_WhenGenerated_ThenNoCyclicValidatorIsEmitted(bool generic)
    {
        const string common = """
            using ResulTus.Contracts;
            using System.Collections.Generic;
            namespace Sample;
            public sealed class Rule : IContractRule<string>
            {
                public bool TryValidate(string value, out string? message) { message = null; return true; }
            }
            """;
        var source = common + (generic ? """
            [Contract] public sealed class Node<T>
            {
                [ContractRule(typeof(Rule), Inject = true)] public string Name { get; set; } = "";
                public Node<List<T>>? Next { get; set; }
            }
            """ : """
            [Contract] public sealed class First
            {
                [ContractRule(typeof(Rule), Inject = true)] public string Name { get; set; } = "";
                public Second? Next { get; set; }
            }
            [Contract] public sealed class Second { public First? Next { get; set; } }
            """);
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().HaveCount(generic ? 1 : 2);
        run.Diagnostics.Should().OnlyContain(x => x.Id == "RESULTCONTRACT008" && x.GetMessage().Contains("cycle"));
        run.Sources.Should().BeEmpty();
        run.ShouldCompile();
    }
}
