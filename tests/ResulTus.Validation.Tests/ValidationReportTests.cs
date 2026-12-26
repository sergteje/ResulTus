// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;

namespace ResulTus.Validation.Tests;

/// <summary>
/// Tests the opt-in report without changing the existing validation failure contract.
/// </summary>
public sealed class ValidationReportTests
{
    /// <summary>GIVEN no incidents, WHEN inspected, THEN neither errors nor warnings exist.</summary>
    [Fact]
    public void EmptyReport_ShouldNotHaveErrorsOrWarnings()
    {
        var report = new ValidationReport([]);

        report.HasErrors.Should().BeFalse();
        report.HasWarnings.Should().BeFalse();
        report.Incidents.Should().BeEmpty();
        report.ForField(string.Empty).Should().BeEmpty();
        Action project = () => report.ToValidationErrors();
        project.Should().Throw<InvalidOperationException>();
    }

    /// <summary>GIVEN warning-only validation, WHEN inspected, THEN the report is not a failure.</summary>
    [Fact]
    public void WarningOnlyReport_ShouldNotHaveErrors()
    {
        var warning = new ValidationIncident(new("Order", "Review quantity", "ORDER"), ValidationSeverity.Warning);
        var report = new ValidationReport([warning]);

        report.HasErrors.Should().BeFalse();
        report.HasWarnings.Should().BeTrue();
        report.Incidents.Should().Equal(warning);
        Action project = () => report.ToValidationErrors();
        project.Should().Throw<InvalidOperationException>();
    }

    /// <summary>GIVEN errors only, WHEN projected, THEN the existing typed failure behaves unchanged.</summary>
    [Fact]
    public void ErrorOnlyReport_ShouldHaveNoWarnings()
    {
        var incident = new ValidationIncident(new("Name", "Required", "REQUIRED"));
        var report = new ValidationReport([incident]);

        report.HasErrors.Should().BeTrue();
        report.HasWarnings.Should().BeFalse();
        report.ToValidationErrors().Issues.Should().Equal(incident.Issue);
    }

    /// <summary>GIVEN errors, duplicate errors and a warning, WHEN projected, THEN legacy fields and order survive.</summary>
    [Fact]
    public void MixedReport_ShouldProjectOnlyErrorsWithoutLosingOriginalIncidents()
    {
        var first = new ValidationIncident(new("Items[0].Quantity", "Required", "QUANTITY"));
        var warning = new ValidationIncident(new("Items[0]", "Check stock", "QUANTITY"), ValidationSeverity.Warning);
        var last = new ValidationIncident(new(string.Empty, "Order rejected"));
        var report = new ValidationReport([first, warning, first, last]);

        report.HasErrors.Should().BeTrue();
        report.HasWarnings.Should().BeTrue();
        report.Incidents.Should().Equal(first, warning, first, last);

        var errors = report.ToValidationErrors();
        errors.HasErrors.Should().BeTrue();
        errors.Issues.Should().Equal(first.Issue, first.Issue, last.Issue);
        errors.ToDictionary()[first.Issue.Field].Should().Equal("Required", "Required");
        errors.ToError().Message.Should().Be("3 validation failure(s).");
        report.Incidents.Should().Equal(first, warning, first, last);
    }

    /// <summary>GIVEN nested and similarly named fields, WHEN queried, THEN path boundaries and case are respected.</summary>
    [Fact]
    public void ForField_ShouldMatchExactPathAndOnlyDelimitedDescendants()
    {
        var owner = new ValidationIncident(new("Items", "Invalid"));
        var nested = new ValidationIncident(new("Items.Count", "Check", "COLLECTION"), ValidationSeverity.Warning);
        var indexed = new ValidationIncident(new("Items[1].Name", "Required"));
        var unrelated = new ValidationIncident(new("ItemsTotal", "Invalid"));
        var differentCase = new ValidationIncident(new("items.Count", "Invalid"));
        var root = new ValidationIncident(new(string.Empty, "Object invalid"));
        var report = new ValidationReport([indexed, owner, nested, unrelated, differentCase, root, nested]);

        report.ForField("Items").Should().Equal(owner);
        report.ForField("Items", includeDescendants: true).Should().Equal(indexed, owner, nested, nested);
        report.ForField("Items[1]", includeDescendants: true).Should().Equal(indexed);
        report.ForField("items", includeDescendants: true).Should().Equal(differentCase);
        report.ForField("Missing", includeDescendants: true).Should().BeEmpty();
        report.ForField(string.Empty, includeDescendants: true).Should().Equal(root);
    }

    /// <summary>GIVEN a mutable input collection, WHEN it changes, THEN the report remains a read-only snapshot.</summary>
    [Fact]
    public void IncidentList_ShouldBeIndependentAndReadOnly()
    {
        var original = new ValidationIncident(new("A", "Invalid"));
        var replacement = new ValidationIncident(new("B", "Invalid"));
        ValidationIncident[] incidents = [original];
        var report = new ValidationReport(incidents);

        incidents[0] = replacement;

        report.Incidents.Should().Equal(original);
        Action replace = () => ((IList<ValidationIncident>)report.Incidents)[0] = replacement;
        replace.Should().Throw<NotSupportedException>();
        Action replaceQuery = () => ((IList<ValidationIncident>)report.ForField("A"))[0] = replacement;
        replaceQuery.Should().Throw<NotSupportedException>();
    }

    /// <summary>GIVEN invalid report data, WHEN constructing or querying, THEN the invalid arguments are rejected.</summary>
    [Fact]
    public void InvalidArguments_ShouldBeRejected()
    {
        Action nullInput = () => new ValidationReport(null!);
        nullInput.Should().Throw<ArgumentNullException>();
        Action nullField = () => new ValidationReport([new(new(null!, "Invalid"))]);
        nullField.Should().Throw<ArgumentException>();
        Action nullMessage = () => new ValidationReport([new(new("Name", null!))]);
        nullMessage.Should().Throw<ArgumentException>();
        Action defaultIncident = () => new ValidationReport([default]);
        defaultIncident.Should().Throw<ArgumentException>();
        Action unknownSeverity = () => new ValidationReport([new(new("Name", "Invalid"), (ValidationSeverity)99)]);
        unknownSeverity.Should().Throw<ArgumentException>();
        Action nullQuery = () => new ValidationReport([]).ForField(null!);
        nullQuery.Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN an opt-in report, WHEN serialized and restored, THEN severity and original issues are preserved.</summary>
    [Fact]
    public void JsonRoundTrip_ShouldPreserveIncidentsAndLegacyIssueShape()
    {
        var first = new ValidationIncident(new("A", "Invalid", "CODE"));
        var second = new ValidationIncident(new("B", "Review"), ValidationSeverity.Warning);
        var report = new ValidationReport([first, second]);

        var restored = JsonSerializer.Deserialize<ValidationReport>(JsonSerializer.Serialize(report));
        restored.Should().NotBeNull();
        restored!.Incidents.Should().Equal(first, second);
        restored.HasErrors.Should().BeTrue();
        restored.HasWarnings.Should().BeTrue();

        using var legacy = JsonDocument.Parse(JsonSerializer.Serialize(first.Issue));
        legacy.RootElement.EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo(new[] { "Field", "Message", "Code" });
    }
}
