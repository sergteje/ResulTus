// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts.Tests;

/// <summary>Contracts of the runtime attributes and interfaces.</summary>
public class ContractAttributeTests
{
    private sealed class LengthRule : IContractRule<string>
    {
        public bool TryValidate(string value, out string? errorMessage)
        {
            if (value.Length == 0)
            {
                errorMessage = "empty";
                return false;
            }

            errorMessage = null;
            return true;
        }
    }

    private sealed class PassThroughValidator : IContractValidator<string>
    {
        public Result<string, Validation.ValidationErrors> Validate(string instance)
            => Result<string, Validation.ValidationErrors>.Success(instance);
    }

    /// <summary>GIVEN the attributes WHEN configured THEN every value is exposed.</summary>
    [Fact]
    public void Attributes_ShouldExposeTheirConfiguration()
    {
        new ContractAttribute().Should().NotBeNull();

        var required = new ContractRequiredAttribute { Message = "required msg", Code = "REQ" };
        required.Message.Should().Be("required msg");
        required.Code.Should().Be("REQ");

        var min = new ContractMinLengthAttribute(3) { Message = "min", Code = "MIN" };
        min.Length.Should().Be(3);
        min.Message.Should().Be("min");
        min.Code.Should().Be("MIN");

        var max = new ContractMaxLengthAttribute(5) { Message = "max", Code = "MAX" };
        max.Length.Should().Be(5);
        max.Message.Should().Be("max");
        max.Code.Should().Be("MAX");

        var range = new ContractRangeAttribute(-2, 7) { Message = "range", Code = "RANGE" };
        range.Minimum.Should().Be(-2);
        range.Maximum.Should().Be(7);
        range.Message.Should().Be("range");
        range.Code.Should().Be("RANGE");

        var compare = new ContractCompareAttribute("Other") { Message = "cmp", Code = "CMP" };
        compare.OtherProperty.Should().Be("Other");
        compare.Comparison.Should().Be(ContractComparison.Equal);
        compare.Message.Should().Be("cmp");
        compare.Code.Should().Be("CMP");

        new ContractCompareAttribute("Other", ContractComparison.NotEqual)
            .Comparison.Should().Be(ContractComparison.NotEqual);

        var rule = new ContractRuleAttribute(typeof(LengthRule)) { Message = "rule", Code = "RULE" };
        rule.RuleType.Should().Be(typeof(LengthRule));
        rule.Message.Should().Be("rule");
        rule.Code.Should().Be("RULE");

        Enum.GetValues<ContractComparison>().Should().HaveCount(6);
    }

    /// <summary>GIVEN invalid constructor arguments WHEN constructed THEN they throw.</summary>
    [Fact]
    public void Constructors_ShouldRejectInvalidArguments()
    {
        FluentActions.Invoking(() => new ContractMinLengthAttribute(-1))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ContractMaxLengthAttribute(-1))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ContractRangeAttribute(2, 1))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new ContractCompareAttribute(" "))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new ContractCompareAttribute(null!))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new ContractRuleAttribute(null!))
            .Should().Throw<ArgumentNullException>();
    }

    /// <summary>GIVEN the runtime interfaces WHEN implemented THEN they dispatch normally.</summary>
    [Fact]
    public void Interfaces_ShouldBeImplementable()
    {
        IContractRule<string> rule = new LengthRule();
        rule.TryValidate("x", out var message).Should().BeTrue();
        message.Should().BeNull();
        rule.TryValidate(string.Empty, out message).Should().BeFalse();
        message.Should().Be("empty");

        IContractValidator<string> validator = new PassThroughValidator();
        var result = validator.Validate("x");
        result.IsSuccess.Should().BeTrue();
        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be("x");
    }
}
