// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Contracts;

var validator = new FormValidator();
if (!validator.Validate(new Form { Name = "valid" }).IsSuccess || !validator.Validate(new Form()).IsFailure)
    throw new InvalidOperationException("Fluent contract validation failed.");

var nested = new NestedFormValidator();
if (!nested.ValidateWithContext(new NestedForm(new Form { Name = "Ada" }), new ContractValidationContext<string>("Ada")).IsSuccess
    || !nested.ValidateWithContext(new NestedForm(new Form { Name = "Ada" }), new ContractValidationContext<string>("Other")).IsFailure)
    throw new InvalidOperationException("Nested contextual validation failed.");

public sealed record NestedForm(Form Child);

public sealed class NestedFormValidator : ContractValidator<NestedForm>
{
    public NestedFormValidator() => RuleFor(form => form.Child).ChildRules(child =>
        child.RuleFor(form => form.Name).MustWithContext<string>((_, value, context) => value == context.Data));
}

public sealed class Form
{
    public string Name { get; set; } = "";
}

public sealed class FormValidator : ContractValidator<Form>
{
    public FormValidator() => RuleFor(form => form.Name).NotEmpty();
}
