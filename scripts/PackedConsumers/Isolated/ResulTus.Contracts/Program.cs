// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Contracts;

var validator = new FormValidator();
if (!validator.Validate(new Form { Name = "valid" }).IsSuccess || !validator.Validate(new Form()).IsFailure)
    throw new InvalidOperationException("Fluent contract validation failed.");

public sealed class Form
{
    public string Name { get; set; } = "";
}

public sealed class FormValidator : ContractValidator<Form>
{
    public FormValidator() => RuleFor(form => form.Name).NotEmpty();
}
