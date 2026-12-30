// Copyright (c) ResulTus. All rights reserved.

using FluentValidation;
using FluentValidation.Results;
using ResulTus.Validation.FluentValidation;

namespace ResulTus.Validation.Tests;

/// <summary>Exercises opt-in report semantics and unchanged ordinary failures.</summary>
public sealed class SeverityReportAdapterTests
{
    /// <summary>Native warnings and information are advisory, while the ordinary API still returns a failure.</summary>
    [Fact]
    public void WarningAndInformation_ShouldRemainVisibleWithoutBlockingReport()
    {
        var validator = new InlineValidator<Customer>();
        validator.RuleFor(x => x.Name).NotEmpty().WithSeverity(Severity.Warning).WithErrorCode("WARN");
        validator.RuleFor(x => x.Age).GreaterThan(18).WithSeverity(Severity.Info).WithErrorCode("INFO");
        var instance = new Customer();

        var report = instance.ValidateReport(validator);
        report.HasErrors.Should().BeFalse();
        report.HasWarnings.Should().BeTrue();
        report.HasInformation.Should().BeTrue();
        report.Incidents.Select(x => x.Issue.Code).Should().Equal("WARN", "INFO");
        instance.Validate(validator).IsFailure.Should().BeTrue();
        Action project = () => report.ToValidationErrors();
        project.Should().Throw<InvalidOperationException>();
    }

    /// <summary>Unknown native severity is blocking, duplicates stay ordered and state is never projected.</summary>
    [Fact]
    public void MixedReport_ShouldPreserveOrderAndFailClosedOnUnknownSeverity()
    {
        var validator = new InlineValidator<Customer>();
        validator.RuleFor(x => x.Name).Custom((_, context) =>
        {
            context.AddFailure(new ValidationFailure("Name", "Advisory") { ErrorCode = "W", Severity = Severity.Warning, CustomState = new object() });
            context.AddFailure(new ValidationFailure("Other", "Unknown") { ErrorCode = "X", Severity = (Severity)99 });
        });

        var report = new Customer().ValidateAllReport([validator, validator]);
        report.Incidents.Select(x => x.Severity).Should().Equal(
            ValidationSeverity.Warning, ValidationSeverity.Error, ValidationSeverity.Warning, ValidationSeverity.Error);
        report.Incidents.Select(x => x.Issue.Code).Should().Equal("W", "X", "W", "X");
        report.ToValidationErrors().Issues.Select(x => x.Field).Should().Equal("Other", "Other");
    }

    /// <summary>Native selection and call-local data are preserved in sync and async reports.</summary>
    [Fact]
    public async Task Options_ShouldSelectOncePerValidatorAndKeepContextLocal()
    {
        var validator = new InlineValidator<Customer>();
        var calls = 0;
        validator.RuleSet("import", () => validator.RuleFor(x => x.Name).Custom((_, context) =>
        {
            calls++;
            context.RootContextData["operation"].Should().Be("create");
            context.RootContextData["operation"] = "local";
            context.AddFailure(new ValidationFailure("Name", "Review") { Severity = Severity.Warning, ErrorCode = "W" });
        }));
        validator.RuleFor(x => x.Age).GreaterThan(18);
        var data = new Dictionary<string, object> { ["operation"] = "create" };
        var customer = new Customer();
        var sync = customer.ValidateAllReport([validator, validator], options => options.IncludeRuleSets("import"), data);
        var asyncReport = await customer.ValidateAllReportAsync([validator, validator], options => options.IncludeRuleSets("import"), data, TestContext.Current.CancellationToken);
        calls.Should().Be(4);
        sync.Incidents.Should().Equal(asyncReport.Incidents);
        sync.HasErrors.Should().BeFalse();
        data["operation"].Should().Be("create");
        customer.ValidateAllReport(Array.Empty<IValidator<Customer>>()).Incidents.Should().BeEmpty();
    }

    /// <summary>A successful native validation produces an empty report, without changing ordinary success.</summary>
    [Fact]
    public void SuccessfulNativeValidation_ShouldProduceEmptyReport()
    {
        var valid = new Customer { Name = "Ada", Age = 30 };
        var validator = new CustomerValidator();
        valid.ValidateReport(validator).Incidents.Should().BeEmpty();
        valid.Validate(validator).IsSuccess.Should().BeTrue();
    }

    /// <summary>Null arguments remain programming errors in opt-in reports.</summary>
    [Fact]
    public async Task InvalidInputs_ShouldRejectNullValidatorsAndSequences()
    {
        var customer = new Customer();
        Action nullValidator = () => customer.ValidateReport(null!);
        nullValidator.Should().Throw<ArgumentNullException>();
        Action nullSequence = () => customer.ValidateAllReport(null!);
        nullSequence.Should().Throw<ArgumentNullException>();
        Action nullEntry = () => customer.ValidateAllReport([null!]);
        nullEntry.Should().Throw<ArgumentException>();
        Func<Task> nullAsyncEntry = async () => await customer.ValidateAllReportAsync([null!], cancellationToken: TestContext.Current.CancellationToken);
        await nullAsyncEntry.Should().ThrowAsync<ArgumentException>();
        Func<Task> nullAsyncValidator = async () => await customer.ValidateReportAsync(null!, cancellationToken: TestContext.Current.CancellationToken);
        await nullAsyncValidator.Should().ThrowAsync<ArgumentNullException>();
    }

    /// <summary>Pre-cancellation and cancellation requested by an ignoring rule are not converted to reports.</summary>
    [Fact]
    public async Task AsyncReport_ShouldPropagateCancellation()
    {
        using var cts = new CancellationTokenSource();
        var validator = new InlineValidator<Customer>();
        validator.RuleFor(x => x.Name).MustAsync((_, _) =>
        {
            cts.Cancel();
            return Task.FromResult(false);
        }).WithSeverity(Severity.Warning);
        Func<Task> during = async () => await new Customer().ValidateReportAsync(validator, cancellationToken: cts.Token);
        await during.Should().ThrowAsync<OperationCanceledException>();
        Func<Task> before = async () => await new Customer().ValidateAllReportAsync(Array.Empty<IValidator<Customer>>(), cancellationToken: cts.Token);
        await before.Should().ThrowAsync<OperationCanceledException>();
    }
}
