// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Contracts;

var validator = new FormValidator();
if (!validator.Validate(new Form { Name = "valid" }).IsSuccess || !validator.Validate(new Form()).IsFailure)
    throw new InvalidOperationException("Fluent contract validation failed.");

var nested = new NestedFormValidator();
var model = new NestedForm(new Form { Name = "Ada" });
var nestedSuccess = nested.ValidateWithContext(model, new ContractValidationContext<string>("Ada"));
var nestedFailure = nested.ValidateWithContext(model, new ContractValidationContext<string>("Other"));
if (!nestedSuccess.TryGetValue(out var validated) || !ReferenceEquals(model, validated)
    || !nestedFailure.TryGetError(out var errors) || errors is null || errors.Issues.Count != 1
    || errors.Issues[0].Field != "Child.Name" || errors.Issues[0].Code != "CONTEXT")
    throw new InvalidOperationException("Nested contextual validation failed.");

var selected = nested.ValidateSelectedWithContext(model, ["Child.Name"], new ContractValidationContext<string>("Ada"));
var unknown = nested.ValidateSelectedWithContext(model, ["Child.Unknown"], new ContractValidationContext<string>("Ada"));
if (!selected.TryGetValue(out var selectedModel) || !ReferenceEquals(model, selectedModel)
    || !unknown.TryGetError(out var selectionErrors) || selectionErrors is null
    || selectionErrors.Issues.Count != 1 || selectionErrors.Issues[0].Code != "Contract.SelectionNotFound")
    throw new InvalidOperationException("Selected fluent validation failed.");

public sealed record NestedForm(Form Child);

public sealed class NestedFormValidator : ContractValidator<NestedForm>
{
    public NestedFormValidator() => RuleFor(form => form.Child).ChildRules(child =>
        child.RuleFor(form => form.Name).MustWithContext<string>((_, value, context) => value == context.Data)
            .WithErrorCode("CONTEXT"));
}

public sealed class Form
{
    public string Name { get; set; } = "";
}

public sealed class FormValidator : ContractValidator<Form>
{
    public FormValidator() => RuleFor(form => form.Name).NotEmpty();
}
