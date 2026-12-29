// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Validation;

namespace ResulTus.Contracts.Tests;

/// <summary>Verifies post-evaluation reports preserve the semantics of fluent Contracts.</summary>
public sealed class ContractValidationReportTests
{
    /// <summary>Classifying an issue does not re-run skipped dependents or change the ordinary result.</summary>
    [Fact]
    public void Report_ShouldPreserveDependencyOutcomes()
    {
        var validator = new ContractChildRuleBuilder<Model>();
        var dependent = 0;
        validator.RuleFor(x => x.Start).Must(_ => false).WithErrorCode("REVIEW").WithRuleId("start");
        validator.RuleFor(x => x.End).Must(_ => { dependent++; return false; }).DependsOn("start");
        var result = validator.Validate(new Model(1, 2));
        var report = result.ToContractValidationReport(_ => ValidationSeverity.Warning);

        result.IsFailure.Should().BeTrue();
        report.HasErrors.Should().BeFalse();
        report.Incidents.Single().Issue.Code.Should().Be("REVIEW");
        dependent.Should().Be(0);
    }

    /// <summary>Technical selection and dependency errors cannot be downgraded by the projection.</summary>
    [Fact]
    public void SelectedReport_ShouldKeepTechnicalErrorsBlocking()
    {
        var validator = new ContractChildRuleBuilder<Model>();
        validator.RuleFor(x => x.Start).Must(_ => true).WithRuleId("start");
        validator.RuleFor(x => x.End).Must(_ => true).DependsOn("start");
        var model = new Model(1, 2);

        var dependent = validator.ValidateSelected(model, ["End"]).ToContractValidationReport(_ => ValidationSeverity.Information);
        dependent.ToValidationErrors().Issues.Single().Code.Should().Be("Contract.DependencyUnavailable");
        var missing = validator.ValidateSelected(model, ["Missing"]).ToContractValidationReport(_ => ValidationSeverity.Warning);
        missing.ToValidationErrors().Issues.Single().Code.Should().Be("Contract.SelectionNotFound");
        var malformed = validator.ValidateSelected(model, [""]).ToContractValidationReport(_ => ValidationSeverity.Warning);
        malformed.ToValidationErrors().Issues.Single().Code.Should().Be("Contract.SelectionInvalid");
        validator.Validate(model).ToContractValidationReport().Incidents.Should().BeEmpty();
    }

    private sealed record Model(int Start, int End);
}
