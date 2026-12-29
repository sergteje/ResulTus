// Copyright (c) ResulTus. All rights reserved.

using FluentValidation;
using ResulTus.Validation;
using ResulTus.Validation.FluentValidation;

var failed = new Customer().Validate(new CustomerValidator());
if (!failed.Match(_ => false, issues => issues.HasErrors))
    throw new InvalidOperationException("FluentValidation adapter failed.");

var selected = new Customer().ValidateWithOptions(new CustomerValidator(),
    options => options.IncludeRuleSets("create"));
if (!selected.Match(_ => false, issues => issues.Issues[0].Code == "REQUIRED"))
    throw new InvalidOperationException("FluentValidation native selection failed.");

IValidator<Customer>[] validators = [new CustomerValidator(), new OtherCustomerValidator()];
var customer = new Customer();
var ordered = await customer.ValidateAllWithOptionsValueTaskAsync(validators,
    options => options.IncludeRuleSets("create"));
if (!ordered.TryGetError(out var errors) || errors is null
    || !errors.Issues.Select(issue => issue.Code).SequenceEqual(new[] { "REQUIRED", "SECOND" }))
    throw new InvalidOperationException("FluentValidation adapter must preserve ordered typed issues.");

var valid = new Customer { Name = "Ada" };
var success = await valid.ValidateAllWithOptionsValueTaskAsync(validators,
    options => options.IncludeRuleSets("create"));
if (!success.TryGetValue(out var validated) || !ReferenceEquals(valid, validated))
    throw new InvalidOperationException("FluentValidation adapter must preserve the valid instance.");

using var cancelled = new CancellationTokenSource();
cancelled.Cancel();
try
{
    await valid.ValidateAllWithOptionsValueTaskAsync(Array.Empty<IValidator<Customer>>(),
        options => options.IncludeRuleSets("create"), cancellationToken: cancelled.Token);
    throw new InvalidOperationException("FluentValidation adapter swallowed cancellation.");
}
catch (OperationCanceledException exception) when (exception.CancellationToken == cancelled.Token)
{
}

var advisoryValidator = new InlineValidator<Customer>();
advisoryValidator.RuleFor(x => x.Name).NotEmpty().WithSeverity(Severity.Warning).WithErrorCode("WARN");
advisoryValidator.RuleFor(x => x.Name).NotEmpty().WithSeverity(Severity.Info).WithErrorCode("INFO");
var report = await customer.ValidateReportAsync(advisoryValidator);
if (report.HasErrors || !report.HasWarnings || !report.HasInformation
    || !report.Incidents.Select(x => x.Severity).SequenceEqual(new[] { ValidationSeverity.Warning, ValidationSeverity.Information })
    || !customer.Validate(advisoryValidator).IsFailure)
    throw new InvalidOperationException("FluentValidation report must preserve advisory severity without changing the ordinary result.");

public sealed class OtherCustomerValidator : AbstractValidator<Customer>
{
    public OtherCustomerValidator() =>
        RuleSet("create", () => RuleFor(customer => customer.Name).NotEmpty().WithErrorCode("SECOND"));
}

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
