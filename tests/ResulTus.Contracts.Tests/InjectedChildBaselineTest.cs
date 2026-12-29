// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts.Tests;

/// <summary>Reproduces the unsupported child injection before the feature is implemented.</summary>
public sealed class InjectedChildBaselineTest
{
    /// <summary>A child requiring a scoped rule currently prevents the parent from being generated.</summary>
    [Fact]
    public void GivenInjectedChild_WhenGeneratedOnBaseline_ThenParentIsRejected()
    {
        const string source = """
            using ResulTus.Contracts;
            namespace Sample;
            public sealed class ReviewRule : IContractRule<string>
            {
                public bool TryValidate(string value, out string? message)
                { message = null; return true; }
            }
            [Contract] public sealed class Child
            {
                [ContractRule(typeof(ReviewRule), Inject = true)] public string Name { get; set; } = "";
            }
            [Contract] public sealed class Parent { public Child? Inner { get; set; } }
            """;
        var run = ContractGeneratorHarness.Run(source);
        run.Diagnostics.Should().ContainSingle(x => x.Id == "RESULTCONTRACT008");
        run.Sources.Should().ContainSingle(x => x.HintName == "Sample.ChildValidator.g.cs");
        run.ShouldCompile();
    }
}
