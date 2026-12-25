// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Validation;

var issues = new ValidationErrors(new[] { new ValidationIssue("Name", "Name is required") });
if (!issues.HasErrors || issues.ToDictionary()["Name"].Length != 1)
    throw new InvalidOperationException("Validation issue collection failed.");
