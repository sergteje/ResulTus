// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ResulTus.Contracts.Tests;

/// <summary>Regression coverage for property-dependent condition memoization.</summary>
public sealed class PropertyConditionCacheTests
{
    /// <summary>GIVEN a reused condition WHEN distinct properties are validated THEN each chain uses its own value.</summary>
    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(1, 0, false)]
    [InlineData(0, 1, true)]
    [InlineData(1, 0, true)]
    public async Task ReusedCondition_ShouldEvaluateEachPropertyOnce(int a, int b, bool useAsync)
    {
        var checkedValues = new List<int>();
        Func<Model, int, bool> condition = (_, value) =>
        {
            checkedValues.Add(value);
            return value > 0;
        };
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.A)
            .Must(static _ => false).When(condition).WithErrorCode("A.First")
            .Must(static _ => false).When(condition).WithErrorCode("A.Second");
        validator.RuleFor(x => x.B)
            .Must(static _ => false).When(condition).WithErrorCode("B.First");

        var model = new Model(a, b, true);
        var result = useAsync
            ? await validator.ValidateAsync(model, TestContext.Current.CancellationToken)
            : validator.Validate(model);

        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Select(issue => issue.Code).Should().Equal(
            a > 0 ? new[] { "A.First", "A.Second" } : new[] { "B.First" });
        checkedValues.Should().Equal(a, b);
    }

    /// <summary>GIVEN a shared delegate and property aliases WHEN both chains run THEN report paths do not identify their cache entries.</summary>
    [Fact]
    public void ReusedCondition_ShouldNotShareCacheAcrossIdenticalReportedPaths()
    {
        Func<Model, int, bool> condition = static (_, value) => value > 0;
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.A).Must(static _ => false).When(condition)
            .OverridePropertyName("Value").WithErrorCode("First");
        validator.RuleFor(x => x.B).Must(static _ => false).When(condition)
            .OverridePropertyName("Value").WithErrorCode("Second");

        var result = validator.Validate(new Model(0, 1, true));

        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle()
            .Which.Code.Should().Be("Second");
    }

    /// <summary>GIVEN a common model condition WHEN chains are skipped or selected THEN model-only caching and lazy property evaluation are preserved.</summary>
    [Fact]
    public void ModelCondition_ShouldBeSharedAndPropertyCondition_ShouldRemainLazyAcrossCalls()
    {
        int modelChecks = 0;
        var checkedValues = new List<int>();
        Func<Model, bool> modelCondition = model =>
        {
            modelChecks++;
            return model.Enabled;
        };
        Func<Model, int, bool> valueCondition = (_, value) =>
        {
            checkedValues.Add(value);
            return value > 0;
        };
        var validator = new ContractChildRuleBuilder<Model>();
        validator.When(modelCondition, () =>
        {
            validator.RuleFor(x => x.A).Must(static _ => false).When(valueCondition);
            validator.RuleFor(x => x.B).Must(static _ => false).When(valueCondition);
        });

        validator.Validate(new Model(1, 1, false)).IsSuccess.Should().BeTrue();
        checkedValues.Should().BeEmpty();
        modelChecks.Should().Be(1);

        validator.Validate(new Model(0, 1, true)).TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Field.Should().Be("B");
        checkedValues.Should().Equal(0, 1);
        modelChecks.Should().Be(2);

        validator.Validate(new Model(1, 0, true)).TryGetError(out errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Field.Should().Be("A");
        checkedValues.Should().Equal(0, 1, 1, 0);
        modelChecks.Should().Be(3);
    }

    /// <summary>GIVEN the same predicates used across nested collection elements WHEN validating THEN each invocation isolates its own property values.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NestedCollections_ShouldIsolateConditionsPerChainAndElement(bool useAsync)
    {
        var checkedValues = new List<int>();
        Func<Model, int, bool> condition = (_, value) =>
        {
            checkedValues.Add(value);
            return value > 0;
        };
        var validator = new ContractChildRuleBuilder<CollectionModel>();
        validator.RuleForEach(x => x.Items).ChildRules(child =>
        {
            if (useAsync)
            {
                child.RuleFor(x => x.A)
                    .MustAsync(static (_, _) => new ValueTask<bool>(false)).When(condition);
            }
            else
            {
                child.RuleFor(x => x.A).Must(static _ => false).When(condition);
            }

            child.RuleFor(x => x.B).Must(static _ => false).When(condition);
        });
        var model = new CollectionModel([new(0, 1, true), new(1, 0, true)]);
        var result = useAsync
            ? await validator.ValidateAsync(model, TestContext.Current.CancellationToken)
            : validator.Validate(model);

        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Select(issue => issue.Field).Should().Equal("Items[0].B", "Items[1].A");
        checkedValues.Should().Equal(0, 1, 1, 0);
    }

    private sealed record Model(int A, int B, bool Enabled);

    private sealed record CollectionModel(Model[] Items);
}
