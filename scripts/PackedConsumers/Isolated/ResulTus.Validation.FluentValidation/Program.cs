// Copyright (c) ResulTus. All rights reserved.

using FluentValidation;
using ResulTus.Validation.FluentValidation;

var failed = new Customer().Validate(new CustomerValidator());
if (!failed.Match(_ => false, issues => issues.HasErrors))
    throw new InvalidOperationException("FluentValidation adapter failed.");

var selected = new Customer().ValidateWithOptions(new CustomerValidator(),
    options => options.IncludeRuleSets("create"));
if (!selected.Match(_ => false, issues => issues.Issues[0].Code == "REQUIRED"))
    throw new InvalidOperationException("FluentValidation native selection failed.");

public sealed class Customer
{
    public string Name { get; set; } = "";
}

public sealed class CustomerValidator : AbstractValidator<Customer>
{
    public CustomerValidator()
    {
        RuleFor(customer => customer.Name).NotEmpty();
        RuleSet("create", () => RuleFor(customer => customer.Name).NotEmpty().WithErrorCode("REQUIRED"));
    }
}
