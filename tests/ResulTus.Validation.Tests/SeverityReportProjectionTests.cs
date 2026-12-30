// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;

namespace ResulTus.Validation.Tests;

/// <summary>Exercises the additive report substrate independently of validation adapters.</summary>
public sealed class SeverityReportProjectionTests
{
    /// <summary>A completed result can be projected once with explicit severity without changing the result.</summary>
    [Fact]
    public void FromResult_ShouldPreserveIssuesAndExcludeAdvisoryIncidentsFromErrors()
    {
        var issue = new ValidationIssue("Lines[2].Sku", "Review", "SKU");
        var error = new ValidationIssue("Name", "Required", "REQUIRED");
        var info = new ValidationIssue("Date", "Check", "DATE");
        var result = Result<int, ValidationErrors>.Failure(new ValidationErrors([issue, error, issue, info]));
        var report = ValidationReport.FromResult(result, x => x.Code switch
        {
            "SKU" => ValidationSeverity.Warning,
            "DATE" => ValidationSeverity.Information,
            _ => ValidationSeverity.Error,
        });

        report.HasErrors.Should().BeTrue();
        report.HasWarnings.Should().BeTrue();
        report.HasInformation.Should().BeTrue();
        report.Incidents.Select(x => x.Issue).Should().Equal(issue, error, issue, info);
        report.ToValidationErrors().Issues.Should().Equal(error);
        ValidationReport.FromResult(result).ToValidationErrors().Issues.Should().Equal(issue, error, issue, info);
        result.IsFailure.Should().BeTrue();
        ValidationReport.FromResult(Result<int, ValidationErrors>.Success(1)).Incidents.Should().BeEmpty();
    }

    /// <summary>Advisory classifications remain visible, keep their order and never manufacture a failure.</summary>
    [Fact]
    public void AdvisoryOnly_ShouldNotBlockOrProjectToErrors()
    {
        var issue = new ValidationIssue("Lines[1].Sku", "Review", "SKU");
        var result = Result<int, ValidationErrors>.Failure(new ValidationErrors([issue, issue]));
        var calls = 0;
        var report = ValidationReport.FromResult(result, _ =>
        {
            calls++;
            return calls == 1 ? ValidationSeverity.Information : ValidationSeverity.Warning;
        });

        report.HasErrors.Should().BeFalse();
        report.HasWarnings.Should().BeTrue();
        report.HasInformation.Should().BeTrue();
        calls.Should().Be(2);
        report.ForField("Lines", includeDescendants: true).Select(x => x.Severity)
            .Should().Equal(ValidationSeverity.Information, ValidationSeverity.Warning);
        Action project = () => report.ToValidationErrors();
        project.Should().Throw<InvalidOperationException>();
        result.IsFailure.Should().BeTrue();
    }

    /// <summary>The default classifier is error, and undefined internal severity remains invalid.</summary>
    [Fact]
    public void DefaultAndUnknownClassification_ShouldPreserveContract()
    {
        var issue = new ValidationIssue("Name", "Required");
        var result = Result<int, ValidationErrors>.Failure(new ValidationErrors([issue]));
        var report = ValidationReport.FromResult(result);
        report.HasErrors.Should().BeTrue();
        report.HasWarnings.Should().BeFalse();
        report.HasInformation.Should().BeFalse();
        Action unknown = () => ValidationReport.FromResult(result, _ => (ValidationSeverity)99);
        unknown.Should().Throw<ArgumentException>();
    }

    /// <summary>Information retains its enum value, fields and flags through existing JSON representation.</summary>
    [Fact]
    public void Information_ShouldRoundTripWithoutChangingLegacyValues()
    {
        ((int)ValidationSeverity.Error).Should().Be(0);
        ((int)ValidationSeverity.Warning).Should().Be(1);
        ((int)ValidationSeverity.Information).Should().Be(2);
        var incident = new ValidationIncident(new("Date", "Check", "DATE"), ValidationSeverity.Information);
        var report = new ValidationReport([incident]);
        var restored = JsonSerializer.Deserialize<ValidationReport>(JsonSerializer.Serialize(report));

        restored.Should().NotBeNull();
        restored!.Incidents.Should().Equal(incident);
        restored.HasInformation.Should().BeTrue();
        restored.HasWarnings.Should().BeFalse();
        restored.HasErrors.Should().BeFalse();
    }
}
