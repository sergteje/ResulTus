// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using ResulTus.Contracts;
using ResulTus.Validation;

namespace ResulTus.Testing.Tests;

/// <summary>Exercises testing helpers over contract validation results.</summary>
public sealed class ContractValidationAssertionsTests
{
    /// <summary>Field assertions match by path, message and code and fail with clear exceptions.</summary>
    [Fact]
    public void TestValidate_AssertsFieldMessagesCodesAndAbsence()
    {
        var validator = new InlineValidator();
        var failed = validator.TestValidate(new Sample(null, "e"));

        failed.ShouldHaveAnyValidationError();
        failed.ShouldHaveValidationErrorFor(x => x.Name)
            .WithMessage("'Name' must not be empty.")
            .WithErrorCode("Contract.NotEmpty");
        failed.ShouldNotHaveValidationErrorFor(x => x.Email);
        failed.ShouldHaveValidationErrorFor("Name").Issues.Should().HaveCount(1);

        Action missingField = () => failed.ShouldHaveValidationErrorFor(x => x.Email);
        Action unexpectedField = () => failed.ShouldNotHaveValidationErrorFor(x => x.Name);
        Action wrongMessage = () => failed.ShouldHaveValidationErrorFor(x => x.Name).WithMessage("other");
        Action wrongCode = () => failed.ShouldHaveValidationErrorFor(x => x.Name).WithErrorCode("other");
        missingField.Should().Throw<ContractValidationAssertionException>();
        unexpectedField.Should().Throw<ContractValidationAssertionException>();
        wrongMessage.Should().Throw<ContractValidationAssertionException>();
        wrongCode.Should().Throw<ContractValidationAssertionException>();

        var valid = validator.TestValidate(new Sample("ok", "e"));
        valid.ShouldNotHaveAnyValidationError().ShouldNotHaveValidationErrorFor(x => x.Name);
        Action noErrors = () => valid.ShouldHaveAnyValidationError();
        noErrors.Should().Throw<ContractValidationAssertionException>();
    }

    /// <summary>Async helpers await the validator and expose the same assertions.</summary>
    [Fact]
    public async Task TestValidateAsync_AssertsAsyncValidation()
    {
        var validator = new InlineAsyncValidator();
        var failed = await validator.TestValidateAsync(new Sample("", "e"), CancellationToken.None);

        failed.ShouldHaveValidationErrorFor(x => x.Name).WithErrorCode("Contract.NotEmpty");
        var passed = await validator.TestValidateAsync(new Sample("ok", "e"), CancellationToken.None);
        passed.ShouldNotHaveAnyValidationError();
    }

    private sealed record Sample(string? Name, string? Email);

    private sealed class InlineValidator : ContractValidator<Sample>
    {
        public InlineValidator() => RuleFor(x => x.Name).NotEmpty();
    }

    private sealed class InlineAsyncValidator : ContractValidator<Sample>
    {
        public InlineAsyncValidator()
            => RuleFor(x => x.Name).MustAsync(static async (value, _) =>
            {
                await Task.Yield();
                return !string.IsNullOrEmpty(value);
            }).WithErrorCode("Contract.NotEmpty");
    }

    private sealed class MissingDetails : IContractValidator<Sample>, IContractAsyncValidator<Sample>
    {
        public Result<Sample, ValidationErrors> Validate(Sample instance) => default;

        public ValueTask<Result<Sample, ValidationErrors>> ValidateAsync(
            Sample instance, CancellationToken cancellationToken) => default;
    }

    /// <summary>Missing error payloads cannot pass validation assertions.</summary>
    [Fact]
    public async Task MissingDetails_ShouldNotReportSuccess()
    {
        var validator = new MissingDetails();
        var sample = new Sample(null, null);
        Assert.Throws<InvalidOperationException>(() => validator.TestValidate(sample));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            validator.TestValidateAsync(sample, TestContext.Current.CancellationToken));
    }
}
