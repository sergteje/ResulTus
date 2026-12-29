// Copyright (c) ResulTus. All rights reserved.

using System.Globalization;
using ResulTus.Validation;

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises opt-in fluent property-path selection without changing full validation.</summary>
public sealed class ContractSelectionTests
{
    /// <summary>Only the selected descendant is evaluated, not sibling or ancestor callbacks.</summary>
    [Fact]
    public void GivenLeafSelection_WhenValidating_ThenExcludedCallbacksAreNotInvoked()
    {
        int excluded = 0;
        var validator = new ContractChildRuleBuilder<Form>();
        validator.RuleFor(x => x.Address).Must(_ =>
        {
            excluded++;
            return false;
        }).ChildRules(child =>
        {
            child.RuleFor(x => x!.PostCode).NotEmpty();
            child.When(_ =>
            {
                excluded++;
                return true;
            }, () => child.RuleFor(x => x!.City).Must(_ =>
            {
                excluded++;
                return false;
            }));
        });
        validator.RuleFor(x =>
        {
            excluded++;
            return x.Root;
        }, propertyName: nameof(Form.Root)).NotEmpty();

        var model = new Form(new Address("", ""), [], "");
        var result = validator.ValidateSelected(model, ["Address.PostCode", "Address.PostCode"]);
        Fields(result).Should().Equal("Address.PostCode");
        excluded.Should().Be(0);
        Fields(validator.Validate(model)).Should().Equal("Address", "Address.PostCode", "Address.City", "Root");
        excluded.Should().Be(4);
    }

    /// <summary>Parent paths select the complete subtree and preserve rule order.</summary>
    [Fact]
    public void GivenParentSelection_WhenValidating_ThenDescendantsRunInDeclarationOrder()
    {
        var validator = new FormValidator();
        var model = new Form(new Address("", ""), [], "");
        Fields(validator.ValidateSelected(model, ["Address"])).Should().Equal("Address.PostCode", "Address.City");
        Fields(validator.ValidateSelected(model, ["Address.PostCode"])).Should().Equal("Address.PostCode");
        Fields(validator.Validate(model)).Should().Equal("Address.PostCode", "Address.City", "Root");
    }

    /// <summary>Index and wildcard selection preserve index order without touching other element rules.</summary>
    [Fact]
    public void GivenIndexedAndWildcardSelections_WhenValidating_ThenOnlySelectedElementFieldsRun()
    {
        var validator = new FormValidator();
        var model = new Form(null, [new Address("", ""), new Address("", ""), null], "");
        Fields(validator.ValidateSelected(model, ["Lines[1].PostCode"])).Should().Equal("Lines[1].PostCode");
        Fields(validator.ValidateSelected(model, ["Lines[*].PostCode", "Lines[1].PostCode"]))
            .Should().Equal("Lines[0].PostCode", "Lines[1].PostCode");
        Fields(validator.ValidateSelected(model, ["Lines[0]", "Lines[1].City"]))
            .Should().Equal("Lines[0].PostCode", "Lines[0].City", "Lines[1].City");
    }

    /// <summary>Malformed, unknown and unreachable selections fail without pretending validation succeeded.</summary>
    [Theory]
    [InlineData("", "Contract.SelectionInvalid")]
    [InlineData("Lines[01].City", "Contract.SelectionInvalid")]
    [InlineData("Lines[-1].City", "Contract.SelectionInvalid")]
    [InlineData("Address..City", "Contract.SelectionInvalid")]
    [InlineData("Address.City", "Contract.SelectionNotFound")]
    [InlineData("Missing", "Contract.SelectionNotFound")]
    [InlineData("Lines[0].City", "Contract.SelectionNotFound")]
    [InlineData("Lines[*].City", "Contract.SelectionNotFound")]
    public void GivenInvalidOrUnreachablePath_WhenValidating_ThenResultHasTypedIssue(string path, string code)
    {
        var result = new FormValidator().ValidateSelected(new Form(null, [], ""), [path]);
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Code.Should().Be(code);
    }

    /// <summary>Nested selection remains rooted across multiple fluent child levels.</summary>
    [Fact]
    public void GivenNestedCollectionInsideChild_WhenSelectingLeaf_ThenGlobalPathIsRetained()
    {
        var validator = new ContractChildRuleBuilder<Envelope>();
        validator.RuleFor(x => x.Inner).SetValidator<Form>(new FormValidator());
        var model = new Envelope(new Form(null, [new Address("", ""), new Address("", "")], ""));
        var failure = validator.ValidateSelected(model, ["Inner.Lines[1].City"]);
        failure.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Field.Should().Be("Inner.Lines[1].City");
    }

    /// <summary>A selected named leaf uses the explicit culture supplied by its caller.</summary>
    [Fact]
    public void GivenSelectedContextCulture_WhenRuleFails_ThenMessageUsesThatCulture()
    {
        var validator = new ContractChildRuleBuilder<AmountForm>();
        validator.RuleFor(x => x.Amount).MustWithContext<decimal>((_, value, context) => value <= context.Data)
            .WithMessage("{PropertyValue}");
        var result = validator.ValidateSelectedWithContext(new AmountForm(12.5m), ["Amount"],
            new ContractValidationContext<decimal>(10m, new CultureInfo("es-ES")));
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Message.Should().Be("12,5");
    }

    /// <summary>Empty selection is not the same as legacy full validation.</summary>
    [Fact]
    public void GivenEmptySelection_WhenValidating_ThenResultRejectsIt()
    {
        var result = new FormValidator().ValidateSelected(new Form(null, [], "valid"), []);
        result.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Code.Should().Be("Contract.SelectionInvalid");
    }

    /// <summary>Opaque interface children remain whole-only rather than running unselected rules.</summary>
    [Fact]
    public void GivenOpaqueChild_WhenSelectingLeaf_ThenItIsNotCalled()
    {
        var child = new OpaqueAddressValidator();
        var validator = new ContractChildRuleBuilder<Form>();
        validator.RuleFor(x => x.Address).SetValidator((IContractValidator<Address>)child);
        var model = new Form(new Address("", ""), [], "");
        var missing = validator.ValidateSelected(model, ["Address.City"]);
        missing.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Code.Should().Be("Contract.SelectionNotFound");
        child.Calls.Should().Be(0);
        Fields(validator.ValidateSelected(model, ["Address"])).Should().Equal("Address.City");
        child.Calls.Should().Be(1);
    }

    /// <summary>A concrete fluent child created from a factory receives the same selected path.</summary>
    [Fact]
    public void GivenFluentFactory_WhenSelectingLeaf_ThenChildSelectionIsPropagated()
    {
        var validator = new ContractChildRuleBuilder<Form>();
        validator.RuleFor(x => x.Address).SetValidator<Address>(() => new AddressValidator());
        Fields(validator.ValidateSelected(new Form(new Address("", ""), [], ""), ["Address.City"]))
            .Should().Equal("Address.City");
    }

    /// <summary>Typed context and culture flow through selected child rules under named parent rule sets.</summary>
    [Fact]
    public void GivenSelectedContextAndRuleSet_WhenValidating_ThenDefaultChildRulesUseThatContext()
    {
        var validator = new ContractChildRuleBuilder<Form>();
        validator.RuleSet("Import", () => validator.RuleFor(x => x.Address)
            .ChildRules(child =>
            {
                child.RuleFor(x => x!.PostCode).MustWithContext<string>((_, value, context) => value == context.Data);
                child.RuleSet("Import", () => child.RuleFor(x => x!.City).Must(_ => false));
            }));

        var model = new Form(new Address("bad", ""), [], "");
        var context = new ContractValidationContext<string>("expected", CultureInfo.InvariantCulture);
        Fields(validator.ValidateSelectedWithContext(model, ["Address.PostCode"], context, "Import"))
            .Should().Equal("Address.PostCode");
        var missing = validator.ValidateSelectedWithContext(model, ["Address.PostCode"], context);
        missing.TryGetError(out var errors).Should().BeTrue();
        errors!.Issues.Should().ContainSingle().Which.Code.Should().Be("Contract.SelectionNotFound");
    }

    /// <summary>Concurrent selected async invocations keep their paths and typed context isolated.</summary>
    [Fact]
    public async Task GivenConcurrentSelections_WhenChildAwaits_ThenPathsAndContextsAreIndependent()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int count = 0;
        async ValueTask<bool> Check(string value, ContractValidationContext<string> context)
        {
            if (Interlocked.Increment(ref count) == 2)
                entered.TrySetResult();
            await release.Task;
            return value == context.Data;
        }

        var validator = new ContractChildRuleBuilder<Form>();
        validator.RuleFor(x => x.Address).ChildRules(child =>
        {
            child.RuleFor(x => x!.PostCode).MustAsyncWithContext<string>((_, value, context, _) => Check(value, context));
            child.RuleFor(x => x!.City).MustAsyncWithContext<string>((_, value, context, _) => Check(value, context));
        });
        var model = new Form(new Address("A", "B"), [], "");
        var token = TestContext.Current.CancellationToken;
        var first = validator.ValidateSelectedAsyncWithContext(model, ["Address.PostCode"],
            new ContractValidationContext<string>("A"), token).AsTask();
        var second = validator.ValidateSelectedAsyncWithContext(model, ["Address.City"],
            new ContractValidationContext<string>("Other"), token).AsTask();
        try { entered.Task.IsCompletedSuccessfully.Should().BeTrue(); }
        finally { release.TrySetResult(); }
        (await first).IsSuccess.Should().BeTrue();
        Fields(await second).Should().Equal("Address.City");
    }

    /// <summary>Cancellation before execution and after an ignoring callback still propagates.</summary>
    [Fact]
    public async Task GivenSelectedAsyncRule_WhenTokenIsCancelled_ThenNoFailureOrLaterCallbackIsReturned()
    {
        using var source = new CancellationTokenSource();
        int calls = 0;
        var validator = new ContractChildRuleBuilder<Form>();
        validator.RuleFor(x => x.Address).ChildRules(child =>
        {
            child.RuleFor(x => x!.PostCode).MustAsync(async (_, _) =>
            {
                calls++;
                await Task.Yield();
                source.Cancel();
                return false;
            });
            child.RuleFor(x => x!.City).Must(_ =>
            {
                calls++;
                return false;
            });
        });
        var model = new Form(new Address("", ""), [], "");
        Func<Task> run = () => validator.ValidateSelectedAsync(model, ["Address"], source.Token).AsTask();
        (await run.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        calls.Should().Be(1);
        await run.Should().ThrowAsync<OperationCanceledException>();
        calls.Should().Be(1);
    }

    private static IEnumerable<string> Fields(Result<Form, ValidationErrors> result)
    {
        result.TryGetError(out var errors).Should().BeTrue();
        return errors!.Issues.Select(issue => issue.Field);
    }

    private sealed record Address(string PostCode, string City);
    private sealed record Form(Address? Address, Address?[] Lines, string Root);
    private sealed record Envelope(Form Inner);
    private sealed record AmountForm(decimal Amount);

    private sealed class AddressValidator : ContractValidator<Address>
    {
        public AddressValidator()
        {
            RuleFor(x => x.PostCode).NotEmpty();
            RuleFor(x => x.City).NotEmpty();
        }
    }

    private sealed class FormValidator : ContractValidator<Form>
    {
        public FormValidator()
        {
            RuleFor(x => x.Address).ChildRules(child =>
            {
                child.RuleFor(x => x!.PostCode).NotEmpty();
                child.RuleFor(x => x!.City).NotEmpty();
            });
            RuleForEach(x => x.Lines).ChildRules(child =>
            {
                child.RuleFor(x => x!.PostCode).NotEmpty();
                child.RuleFor(x => x!.City).NotEmpty();
            });
            RuleFor(x => x.Root).NotEmpty();
        }
    }

    private sealed class OpaqueAddressValidator : IContractValidator<Address>
    {
        public int Calls { get; private set; }

        public Result<Address, ValidationErrors> Validate(Address instance)
        {
            Calls++;
            return Result<Address, ValidationErrors>.Failure(
                new ValidationErrors([new ValidationIssue("City", "Required", "TEST")]));
        }
    }
}
