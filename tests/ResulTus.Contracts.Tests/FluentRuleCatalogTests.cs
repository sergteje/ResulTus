// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using ResulTus.Validation;

namespace ResulTus.Contracts.Tests;

/// <summary>Exercises the fluent value rules and message modifiers.</summary>
public sealed class FluentRuleCatalogTests
{
    /// <summary>Length rules accept nulls, strings, arrays and collections.</summary>
    [Fact]
    public void Length_ReportsActualLengthAndPreservesNullSkip()
    {
        var validator = new Inline<Lengths>(rules =>
        {
            rules.For(x => x.Text).Length(2, 4)
                .WithMessage("{{{PropertyName}}}: {TotalLength} not in {MinLength}–{MaxLength}");
            rules.For(x => x.Array).MinimumLength(2);
            rules.For(x => x.Collection).MaximumLength(2);
        });

        var (_, _, errors) = validator.Validate(new("a", [1], new List<int> { 1, 2, 3 }));
        errors!.Issues.Should().Equal(
            new ValidationIssue("Text", "{Text}: 1 not in 2–4", "Contract.Length"),
            new ValidationIssue("Array", "'Array' must have a minimum length of 2. Actual: 1.", "Contract.MinimumLength"),
            new ValidationIssue("Collection", "'Collection' must have a maximum length of 2. Actual: 3.", "Contract.MaximumLength"));
        validator.Validate(new(null, null, null)).IsSuccess.Should().BeTrue();
        validator.Validate(new("abcd", [1, 2], new List<int> { 1, 2 })).IsSuccess.Should().BeTrue();
    }

    /// <summary>Invalid bounds are rejected during validator construction.</summary>
    [Fact]
    public void LengthAndRange_RejectInvalidBoundsAtConstruction()
    {
        Action length = () => _ = new Inline<Box<string>>(r => r.For(x => x.Value).Length(2, 1));
        Action min = () => _ = new Inline<Box<string>>(r => r.For(x => x.Value).MinimumLength(-1));
        Action max = () => _ = new Inline<Box<string>>(r => r.For(x => x.Value).MaximumLength(-1));
        Action inclusive = () => _ = new Inline<Box<int>>(r => r.For(x => x.Value).InclusiveBetween(3, 2));
        Action exclusive = () => _ = new Inline<Box<int>>(r => r.For(x => x.Value).ExclusiveBetween(3, 3));

        length.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("max");
        min.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("min");
        max.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("max");
        inclusive.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("to");
        exclusive.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("to");
    }

    /// <summary>Every comparison distinguishes equality from strict bounds and skips absent values.</summary>
    [Theory]
    [InlineData(0, "GreaterThan", "GreaterThanOrEqualTo", "InclusiveBetween", "ExclusiveBetween", "Equal")]
    [InlineData(1, "GreaterThan", "ExclusiveBetween", "NotEqual")]
    [InlineData(2, "LessThan", "ExclusiveBetween", "Equal")]
    [InlineData(3, "LessThan", "LessThanOrEqualTo", "InclusiveBetween", "ExclusiveBetween", "Equal")]
    public void Comparisons_ReportOnlyFailedRules(int input, params string[] ruleNames)
    {
        var validator = new Inline<Box<int?>>(rules => rules.For(x => x.Value)
            .GreaterThan(1).GreaterThanOrEqualTo(1).LessThan(2).LessThanOrEqualTo(2)
            .InclusiveBetween(1, 2).ExclusiveBetween(1, 2).Equal(1).NotEqual(1));

        var (_, _, errors) = validator.Validate(new(input));

        var codes = Array.ConvertAll(ruleNames, static name => $"Contract.{name}");
        errors!.Issues.Should().AllSatisfy(issue => issue.Field.Should().Be("Value"));
        System.Linq.Enumerable.Select(errors.Issues, issue => issue.Code).Should().Equal(codes);
        validator.Validate(new(null)).IsSuccess.Should().BeTrue();
    }

    /// <summary>The email rule checks one non-edge at sign and rejects whitespace.</summary>
    [Theory]
    [InlineData("alice@example", true)]
    [InlineData("", false)]
    [InlineData("@example", false)]
    [InlineData("alice@", false)]
    [InlineData("a@b@c", false)]
    [InlineData("alice @example", false)]
    [InlineData(null, true)]
    public void EmailAddress_ChecksBasicShape(string? email, bool expected)
    {
        var validator = new Inline<Box<string?>>(rules => rules.For(x => x.Value).EmailAddress());
        var (ok, _, errors) = validator.Validate(new(email));
        ok.Should().Be(expected);
        if (!expected)
        {
            errors!.Issues.Should().Equal(new ValidationIssue(
                "Value", "'Value' must be an email address.", "Contract.EmailAddress"));
        }
    }

    /// <summary>Regex patterns match the full string and preserve their original failure text.</summary>
    [Fact]
    public void Matches_RequiresAFullMatchAndCompilesThePatternDuringConstruction()
    {
        var validator = new Inline<Box<string?>>(rules => rules.For(x => x.Value).Matches("ab|a"));
        Action invalid = () => _ = new Inline<Box<string>>(rules => rules.For(x => x.Value).Matches("["));
        var (_, _, errors) = validator.Validate(new("ab\n"));

        errors!.Issues.Should().Equal(new ValidationIssue(
            "Value", "'Value' must match 'ab|a'.", "Contract.Matches"));
        validator.Validate(new("ab")).IsSuccess.Should().BeTrue();
        validator.Validate(new("a")).IsSuccess.Should().BeTrue();
        validator.Validate(new(null)).IsSuccess.Should().BeTrue();
        invalid.Should().Throw<RegexParseException>();
    }

    /// <summary>Custom templates and error codes apply only to the preceding rule.</summary>
    [Fact]
    public void MessageModifiers_UseRuntimeValuesAndDoNotRewriteUnknownTokens()
    {
        var validator = new Inline<Box<int>>(rules => rules.For(x => x.Value)
            .GreaterThan(9).WithMessage("'{PropertyName}'={PropertyValue}; min={ComparisonValue} {unknown}")
            .WithErrorCode("TooLow")
            .Equal(4).WithMessage(model => $"{model.Value}: {model.Value + 1}")
            .Equal(5).WithMessage((_, value) => $"{value}: {value + 2}")
            .InclusiveBetween(7, 8).WithMessage("{From}..{To}")
            .Equal(6).WithMessage("{0}/{1}", "first", 2));

        var (_, _, errors) = validator.Validate(new(3));

        errors!.Issues.Should().Equal(
            new ValidationIssue("Value", "'Value'=3; min=9 {unknown}", "TooLow"),
            new ValidationIssue("Value", "3: 4", "Contract.Equal"),
            new ValidationIssue("Value", "3: 5", "Contract.Equal"),
            new ValidationIssue("Value", "7..8", "Contract.InclusiveBetween"),
            new ValidationIssue("Value", "first/2", "Contract.Equal"));
    }

    private sealed record Lengths(string? Text, int[]? Array, IReadOnlyCollection<int>? Collection);
    private sealed record Box<T>(T Value);

    private sealed class Inline<T> : ContractValidator<T>
    {
        internal Inline(Action<Inline<T>> configure) => configure(this);

        internal ContractRuleBuilder<T, TProperty> For<TProperty>(
            Func<T, TProperty> getter, [CallerArgumentExpression(nameof(getter))] string? expression = null)
            => RuleFor(getter, getterExpression: expression);
    }
}
