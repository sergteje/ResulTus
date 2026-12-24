// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ResulTus.Validation;

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises rule sets, localization, enum, precision and dynamic pattern rules.</summary>
public sealed class FluentAdvancedFeaturesTests
{
    private enum Color
    {
        Red,
        Green,
    }

    /// <summary>Rule sets run only when selected, both synchronously and asynchronously.</summary>
    [Fact]
    public async Task RuleSet_SelectsOnlyMatchingChains()
    {
        var validator = new Inline<Model>(r =>
        {
            r.For(x => x.Name).NotEmpty();
            r.RuleSet("Create", () => r.For(x => x.Email).NotEmpty());
            r.RuleSet("Update", () => r.For(x => x.Code).NotEmpty());
        });
        var model = new Model("", "", "", Color.Green, 1.25m);

        var defaultResult = validator.Validate(model);
        IssueFields(defaultResult).Should().Equal("Name");
        IssueFields(validator.Validate(model, "Create")).Should().Equal("Email");
        IssueFields(validator.Validate(model, "Create", "Update")).Should().Equal("Email", "Code");
        validator.Validate(model, "Missing").IsSuccess.Should().BeTrue();
        var asyncResult = await validator.ValidateAsync(model, CancellationToken.None, "Update");
        IEnumerable<string> asyncFields = asyncResult.TryGetError(out var asyncErrors) && asyncErrors is not null
            ? asyncErrors.Issues.Select(i => i.Field)
            : [];
        asyncFields.Should().Equal("Code");
        Action nullSets = () => validator.Validate(model, (string[])null!);
        nullSets.Should().Throw<ArgumentNullException>();
        Action blankSet = () => validator.Validate(model, " ");
        blankSet.Should().Throw<ArgumentException>();
    }

    /// <summary>Message providers localize templates by code and fall back to the original text.</summary>
    [Fact]
    public void MessageProvider_LocalizesTemplatesAndKeepsPlaceholders()
    {
        var provider = new LocalizedValidator();
        var (_, _, errors) = provider.Validate(new Model("", "", "", Color.Green, 1.25m));

        errors!.Issues.Should().ContainSingle();
        errors.Issues[0].Message.Should().Be("Name no puede estar vacío.");
    }

    /// <summary>Enum value and enum name rules check defined values without accepting unknown names.</summary>
    [Fact]
    public void EnumRules_ValidateValuesAndNames()
    {
        var validator = new Inline<Model>(r =>
        {
            r.For(x => x.Color).IsInEnum();
            r.For(x => x.Email).IsEnumName<Color>(caseSensitive: false);
        });

        var (_, _, errors) = validator.Validate(new Model("", "red", "", (Color)99, 0m));
        errors!.Issues.Should().Equal(
            new ValidationIssue("Color", "'Color' must be a defined value of 'Color'.", "Contract.IsInEnum"));
        validator.Validate(new Model("", "RED", "", Color.Red, 0m)).IsSuccess.Should().BeTrue();
        var (_, _, nameErrors) = validator.Validate(new Model("", "blue", "", Color.Red, 0m));
        nameErrors!.Issues.Should().Equal(
            new ValidationIssue("Email", "'Email' must be a valid name of 'Color'.", "Contract.IsEnumName"));
        Action wrongEnum = () => _ = new Inline<Model>(r => r.For(x => x.Email).IsInEnum());
        Action wrongString = () => _ = new Inline<Model>(r => r.For(x => x.Color).IsEnumName<Color>());
        wrongEnum.Should().Throw<InvalidOperationException>();
        wrongString.Should().Throw<InvalidOperationException>();
    }

    /// <summary>PrecisionScale enforces total digits, decimal places and the trailing-zero option.</summary>
    [Fact]
    public void PrecisionScale_ValidatesPrecisionScaleAndTrailingZeros()
    {
        var exact = new Inline<Model>(r => r.For(x => x.Amount).PrecisionScale(5, 2));
        var ignoring = new Inline<Model>(r => r.For(x => x.Amount).PrecisionScale(5, 2, ignoreTrailingZeros: true));

        exact.Validate(new Model("", "", "", Color.Green, 123.45m)).IsSuccess.Should().BeTrue();
        exact.Validate(new Model("", "", "", Color.Green, 1234.56m)).IsSuccess.Should().BeFalse();
        exact.Validate(new Model("", "", "", Color.Green, 1.2300m)).IsSuccess.Should().BeFalse();
        ignoring.Validate(new Model("", "", "", Color.Green, 1.2300m)).IsSuccess.Should().BeTrue();
        var (_, _, errors) = exact.Validate(new Model("", "", "", Color.Green, 1.234m));
        errors!.Issues.Should().Equal(new ValidationIssue(
            "Amount",
            "'Amount' must have a precision of at most 5 digits and a scale of at most 2 decimal places.",
            "Contract.PrecisionScale"));
        Action badScale = () => _ = new Inline<Model>(r => r.For(x => x.Amount).PrecisionScale(2, 3));
        Action badPrecision = () => _ = new Inline<Model>(r => r.For(x => x.Amount).PrecisionScale(-1, 0));
        Action badType = () => _ = new Inline<Model>(r => r.For(x => x.Name).PrecisionScale(5, 2));
        badScale.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("scale");
        badPrecision.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("precision");
        badType.Should().Throw<InvalidOperationException>();
    }

    /// <summary>Matches options and dynamic pattern providers keep full-string matching.</summary>
    [Fact]
    public void Matches_SupportsOptionsAndDynamicPatterns()
    {
        var validator = new Inline<Model>(r =>
        {
            r.For(x => x.Name).Matches("^[a-z]+$", RegexOptions.IgnoreCase);
            r.For(x => x.Email).Matches(model => model.Code!);
        });

        validator.Validate(new Model("ABC", "x", "x", Color.Green, 0m)).IsSuccess.Should().BeTrue();
        var (_, _, errors) = validator.Validate(new Model("A1", "xy", "x", Color.Green, 0m));
        errors!.Issues.Should().Equal(
            new ValidationIssue("Name", "'Name' must match '^[a-z]+$'.", "Contract.Matches"),
            new ValidationIssue("Email", "'Email' must match 'x'.", "Contract.Matches"));
        var nullPattern = new Inline<Model>(r => r.For(x => x.Email).Matches(_ => (string)null!));
        Action run = () => nullPattern.Validate(new Model("ok", "x", "x", Color.Green, 0m));
        run.Should().Throw<InvalidOperationException>().WithMessage("*null*");
    }

    private sealed record Model(string? Name, string? Email, string? Code, Color Color, decimal Amount);

    private sealed class LocalizedValidator : ContractValidator<Model>
    {
        public LocalizedValidator()
        {
            MessageProvider = (code, template) => code == "Contract.NotEmpty"
                ? "{PropertyName} no puede estar vacío."
                : null;
            RuleFor(x => x.Name).NotEmpty();
        }
    }

    private sealed class Inline<T> : ContractValidator<T>
    {
        internal Inline(Action<Inline<T>> configure) => configure(this);

        internal ContractRuleBuilder<T, TProperty> For<TProperty>(
            Func<T, TProperty> getter, [CallerArgumentExpression(nameof(getter))] string? expression = null)
            => RuleFor(getter, getterExpression: expression);

        internal new void RuleSet(string name, Action rules) => base.RuleSet(name, rules);
    }

    private static IEnumerable<string> IssueFields(Result<Model, ValidationErrors> result)
        => result.TryGetError(out var errors) && errors is not null
            ? errors.Issues.Select(issue => issue.Field)
            : [];
}
