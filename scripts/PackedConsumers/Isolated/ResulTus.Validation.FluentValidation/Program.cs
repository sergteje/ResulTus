// Copyright (c) ResulTus. All rights reserved.

using FluentValidation;
using ResulTus.Validation.FluentValidation;

var failed = new Customer().Validate(new CustomerValidator());
if (!failed.Match(_ => false, issues => issues.HasErrors))
    throw new InvalidOperationException("FluentValidation adapter failed.");

public sealed class Customer
{
    public string Name { get; set; } = "";
}

public sealed class CustomerValidator : AbstractValidator<Customer>
{
    public CustomerValidator() => RuleFor(customer => customer.Name).NotEmpty();
}
