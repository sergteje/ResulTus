// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Validation;

var issues = new ValidationErrors(new[] { new ValidationIssue("Name", "Name is required") });
if (!issues.HasErrors || issues.ToDictionary()["Name"].Length != 1)
    throw new InvalidOperationException("Validation issue collection failed.");

var original = ResulTus.Result<int, ValidationErrors>.Failure(issues);
var report = ValidationReport.FromResult(original, _ => ValidationSeverity.Information);
if (!original.IsFailure || report.HasErrors || !report.HasInformation || report.Incidents.Count != 1)
    throw new InvalidOperationException("Validation reports must preserve advisory issues without changing ordinary results.");
