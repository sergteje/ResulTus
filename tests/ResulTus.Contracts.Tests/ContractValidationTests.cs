// Copyright (c) ResulTus. All rights reserved.

using System.Reflection;

namespace ResulTus.Contracts.Tests;

/// <summary>Generated validators for each built-in rule through the public behaviour.</summary>
public class ContractValidationTests
{
    private const string RequiredSource = """
        using ResulTus;
        using ResulTus.Contracts;

        namespace Sample;

        [Contract]
        public sealed class Form
        {
            [ContractRequired]
            public string? Name { get; set; }

            [ContractRequired(Message = "Age is required", Code = "AGE_REQUIRED")]
            public int? Age { get; set; }

            [ContractRequired]
            public int Count { get; set; }
        }

        public static class Probe
        {
            public static string Valid()
                => __ContractProbe.Describe(FormValidator.Instance.Validate(new Form { Name = "Ann", Age = 1, Count = 0 }));

            public static string NullName()
                => __ContractProbe.Describe(FormValidator.Instance.Validate(new Form { Name = null, Age = 1, Count = 0 }));

            public static string EmptyName()
                => __ContractProbe.Describe(FormValidator.Instance.Validate(new Form { Name = "", Age = 1, Count = 0 }));

            public static string WhitespaceName()
                => __ContractProbe.Describe(FormValidator.Instance.Validate(new Form { Name = "   ", Age = 1, Count = 0 }));

            public static string NullAge()
                => __ContractProbe.Describe(FormValidator.Instance.Validate(new Form { Name = "Ann", Age = null, Count = 0 }));

            public static string AllInvalid()
                => __ContractProbe.Describe(FormValidator.Instance.Validate(new Form { Name = null, Age = null, Count = -5 }));
        }
        """;

    private const string LengthSource = """
        using System.Collections.Generic;
        using ResulTus;
        using ResulTus.Contracts;

        namespace Sample;

        [Contract]
        public sealed class LengthForm
        {
            [ContractMinLength(2)]
            [ContractMaxLength(4)]
            public string? Code { get; set; }

            [ContractMinLength(1, Message = "At least one number", Code = "NUMBERS_MIN")]
            [ContractMaxLength(2)]
            public List<int>? Numbers { get; set; }

            [ContractMinLength(1)]
            [ContractMaxLength(3)]
            public string[]? Tags { get; set; }
        }

        public static class Probe
        {
            public static string Valid()
                => __ContractProbe.Describe(LengthFormValidator.Instance.Validate(new LengthForm
                {
                    Code = "abc",
                    Numbers = new List<int> { 1, 2 },
                    Tags = new[] { "a" },
                }));

            public static string Nulls()
                => __ContractProbe.Describe(LengthFormValidator.Instance.Validate(new LengthForm
                {
                    Code = null,
                    Numbers = null,
                    Tags = null,
                }));

            public static string ShortCode()
                => __ContractProbe.Describe(LengthFormValidator.Instance.Validate(new LengthForm
                {
                    Code = "a",
                    Numbers = new List<int> { 1 },
                    Tags = new[] { "a" },
                }));

            public static string LongCode()
                => __ContractProbe.Describe(LengthFormValidator.Instance.Validate(new LengthForm
                {
                    Code = "abcde",
                    Numbers = new List<int> { 1 },
                    Tags = new[] { "a" },
                }));

            public static string EmptyString()
                => __ContractProbe.Describe(LengthFormValidator.Instance.Validate(new LengthForm
                {
                    Code = "",
                    Numbers = new List<int> { 1 },
                    Tags = new[] { "a" },
                }));

            public static string EmptyNumbers()
                => __ContractProbe.Describe(LengthFormValidator.Instance.Validate(new LengthForm
                {
                    Code = "abc",
                    Numbers = new List<int>(),
                    Tags = new[] { "a" },
                }));

            public static string TooManyNumbers()
                => __ContractProbe.Describe(LengthFormValidator.Instance.Validate(new LengthForm
                {
                    Code = "abc",
                    Numbers = new List<int> { 1, 2, 3 },
                    Tags = new[] { "a" },
                }));

            public static string TooManyTags()
                => __ContractProbe.Describe(LengthFormValidator.Instance.Validate(new LengthForm
                {
                    Code = "abc",
                    Numbers = new List<int> { 1 },
                    Tags = new[] { "a", "b", "c", "d" },
                }));
        }
        """;

    private const string RangeSource = """
        using ResulTus;
        using ResulTus.Contracts;

        namespace Sample;

        [Contract]
        public sealed class RangeForm
        {
            [ContractRange(1, 10)]
            public int Count { get; set; }

            [ContractRange(-5, 5, Message = "Offset out of range", Code = "OFFSET")]
            public int? Offset { get; set; }

            [ContractRange(0, 100)]
            public byte Level { get; set; }

            [ContractRange(0, 50)]
            public decimal Price { get; set; }
        }

        public static class Probe
        {
            public static string Valid()
                => __ContractProbe.Describe(RangeFormValidator.Instance.Validate(new RangeForm { Count = 10, Offset = null, Level = 100, Price = 0m }));

            public static string BelowMinimum()
                => __ContractProbe.Describe(RangeFormValidator.Instance.Validate(new RangeForm { Count = 0, Offset = null, Level = 1, Price = 1m }));

            public static string AboveMaximum()
                => __ContractProbe.Describe(RangeFormValidator.Instance.Validate(new RangeForm { Count = 11, Offset = null, Level = 1, Price = 1m }));

            public static string OffsetBelow()
                => __ContractProbe.Describe(RangeFormValidator.Instance.Validate(new RangeForm { Count = 5, Offset = -6, Level = 1, Price = 1m }));

            public static string OffsetAbove()
                => __ContractProbe.Describe(RangeFormValidator.Instance.Validate(new RangeForm { Count = 5, Offset = 6, Level = 1, Price = 1m }));

            public static string LevelAbove()
                => __ContractProbe.Describe(RangeFormValidator.Instance.Validate(new RangeForm { Count = 5, Offset = 1, Level = 101, Price = 1m }));

            public static string PriceAbove()
                => __ContractProbe.Describe(RangeFormValidator.Instance.Validate(new RangeForm { Count = 5, Offset = 1, Level = 1, Price = 51m }));
        }
        """;

    private const string CompareSource = """
        using ResulTus;
        using ResulTus.Contracts;

        namespace Sample;

        [Contract]
        public sealed class EqualContract
        {
            [ContractCompare(nameof(Other))]
            public string? Value { get; set; }

            public string? Other { get; set; }
        }

        [Contract]
        public sealed class NotEqualContract
        {
            [ContractCompare(nameof(Other), ContractComparison.NotEqual)]
            public int Value { get; set; }

            public int Other { get; set; }
        }

        [Contract]
        public sealed class LessThanContract
        {
            [ContractCompare(nameof(Other), ContractComparison.LessThan)]
            public int Value { get; set; }

            public int Other { get; set; }
        }

        [Contract]
        public sealed class LessThanOrEqualContract
        {
            [ContractCompare(nameof(Other), ContractComparison.LessThanOrEqual)]
            public int Value { get; set; }

            public int Other { get; set; }
        }

        [Contract]
        public sealed class GreaterThanContract
        {
            [ContractCompare(nameof(Other), ContractComparison.GreaterThan)]
            public int Value { get; set; }

            public int Other { get; set; }
        }

        [Contract]
        public sealed class GreaterThanOrEqualContract
        {
            [ContractCompare(nameof(Other), ContractComparison.GreaterThanOrEqual)]
            public int Value { get; set; }

            public int Other { get; set; }
        }

        public static class Probe
        {
            public static string Equal(bool same)
                => __ContractProbe.Describe(EqualContractValidator.Instance.Validate(new EqualContract { Value = same ? "a" : "b", Other = "a" }));

            public static string EqualBothNull()
                => __ContractProbe.Describe(EqualContractValidator.Instance.Validate(new EqualContract { Value = null, Other = null }));

            public static string NotEqual(int value, int other)
                => __ContractProbe.Describe(NotEqualContractValidator.Instance.Validate(new NotEqualContract { Value = value, Other = other }));

            public static string LessThan(int value, int other)
                => __ContractProbe.Describe(LessThanContractValidator.Instance.Validate(new LessThanContract { Value = value, Other = other }));

            public static string LessThanOrEqual(int value, int other)
                => __ContractProbe.Describe(LessThanOrEqualContractValidator.Instance.Validate(new LessThanOrEqualContract { Value = value, Other = other }));

            public static string GreaterThan(int value, int other)
                => __ContractProbe.Describe(GreaterThanContractValidator.Instance.Validate(new GreaterThanContract { Value = value, Other = other }));

            public static string GreaterThanOrEqual(int value, int other)
                => __ContractProbe.Describe(GreaterThanOrEqualContractValidator.Instance.Validate(new GreaterThanOrEqualContract { Value = value, Other = other }));
        }
        """;

    private const string RuleSource = """
        using ResulTus;
        using ResulTus.Contracts;

        namespace Sample;

        public sealed class DigitsRule : IContractRule<string>
        {
            public bool TryValidate(string value, out string? errorMessage)
            {
                if (value is not null && value.Contains('1'))
                {
                    errorMessage = "digits are not allowed";
                    return false;
                }

                errorMessage = null;
                return true;
            }
        }

        public sealed class PositiveRule : IContractRule<int>
        {
            public bool TryValidate(int value, out string? errorMessage)
            {
                errorMessage = null;
                return value > 0;
            }
        }

        [Contract]
        public sealed class RuleForm
        {
            [ContractRule(typeof(DigitsRule))]
            public string? Text { get; set; }

            [ContractRule(typeof(PositiveRule), Message = "fallback msg", Code = "CUSTOM")]
            public int Value { get; set; }

            [ContractRule(typeof(PositiveRule))]
            public int Other { get; set; }
        }

        public static class Probe
        {
            public static string Valid()
                => __ContractProbe.Describe(RuleFormValidator.Instance.Validate(new RuleForm { Text = null, Value = 1, Other = 1 }));

            public static string RuleMessage()
                => __ContractProbe.Describe(RuleFormValidator.Instance.Validate(new RuleForm { Text = "a1", Value = 1, Other = 1 }));

            public static string FallbackAndDefault()
                => __ContractProbe.Describe(RuleFormValidator.Instance.Validate(new RuleForm { Text = "abc", Value = 0, Other = 0 }));
        }
        """;

    private const string SimpleContractSource = """
        using ResulTus;
        using ResulTus.Contracts;

        namespace Sample;

        [Contract]
        public sealed class NotPartial
        {
            [ContractRequired]
            public string? Name { get; set; }
        }

        [Contract]
        public sealed class EmptyContract
        {
            public int Value { get; set; }
        }

        [Contract]
        public sealed class EmptyStruct
        {
        }

        [Contract]
        internal sealed class InternalContract
        {
            [ContractRequired]
            public string? Name { get; set; }
        }

        public static class Probe
        {
            public static string NotPartialInvalid()
                => __ContractProbe.Describe(NotPartialValidator.Instance.Validate(new NotPartial()));

            public static string Empty()
                => __ContractProbe.Describe(EmptyContractValidator.Instance.Validate(new EmptyContract { Value = 1 }));

            public static string EmptyStructOk()
                => __ContractProbe.Describe(EmptyStructValidator.Instance.Validate(new EmptyStruct()));

            public static string InternalInvalid()
                => __ContractProbe.Describe(InternalContractValidator.Instance.Validate(new InternalContract()));
        }
        """;

    private const string GlobalNamespaceSource = """
        using ResulTus;
        using ResulTus.Contracts;

        [Contract]
        public sealed class GlobalContract
        {
            [ContractRequired]
            public string? Name { get; set; }
        }

        public static class GlobalProbe
        {
            public static string Validate()
                => __ContractProbe.Describe(GlobalContractValidator.Instance.Validate(new GlobalContract()));
        }
        """;

    /// <summary>GIVEN a required property WHEN null, empty or whitespace THEN it fails with the expected issue.</summary>
    [Fact]
    public void Required_ShouldFailOnMissingAndBlankValues()
    {
        var run = ContractGeneratorHarness.Run(RequiredSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        var assembly = run.Emit();

        Call(assembly, "Valid").Should().Be("ok");
        Call(assembly, "NullName").Should().Be("Name:A value is required.:Contract.Required");
        Call(assembly, "EmptyName").Should().Be("Name:A value is required.:Contract.Required");
        Call(assembly, "WhitespaceName").Should().Be("Name:A value is required.:Contract.Required");
        Call(assembly, "NullAge").Should().Be("Age:Age is required:AGE_REQUIRED");
        Call(assembly, "AllInvalid").Should()
            .Be("Age:Age is required:AGE_REQUIRED|Name:A value is required.:Contract.Required");
    }

    /// <summary>GIVEN length rules WHEN string, array and list lengths vary THEN messages match the kind.</summary>
    [Fact]
    public void Length_ShouldUseStringAndCollectionCounts()
    {
        var run = ContractGeneratorHarness.Run(LengthSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        var assembly = run.Emit();

        Call(assembly, "Valid").Should().Be("ok");
        Call(assembly, "Nulls").Should().Be("ok");
        Call(assembly, "ShortCode").Should().Be("Code:The value must be at least 2 characters long.:Contract.MinLength");
        Call(assembly, "EmptyString").Should().Be("Code:The value must be at least 2 characters long.:Contract.MinLength");
        Call(assembly, "LongCode").Should().Be("Code:The value must be at most 4 characters long.:Contract.MaxLength");
        Call(assembly, "EmptyNumbers").Should().Be("Numbers:At least one number:NUMBERS_MIN");
        Call(assembly, "TooManyNumbers").Should().Be("Numbers:The value must contain at most 2 item(s).:Contract.MaxLength");
        Call(assembly, "TooManyTags").Should().Be("Tags:The value must contain at most 3 item(s).:Contract.MaxLength");
    }

    /// <summary>GIVEN range rules WHEN numeric values fall outside THEN each kind fails as expected.</summary>
    [Fact]
    public void Range_ShouldValidateNumericTypes()
    {
        var run = ContractGeneratorHarness.Run(RangeSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        var assembly = run.Emit();

        Call(assembly, "Valid").Should().Be("ok");
        Call(assembly, "BelowMinimum").Should().Be("Count:The value must be between 1 and 10.:Contract.Range");
        Call(assembly, "AboveMaximum").Should().Be("Count:The value must be between 1 and 10.:Contract.Range");
        Call(assembly, "OffsetBelow").Should().Be("Offset:Offset out of range:OFFSET");
        Call(assembly, "OffsetAbove").Should().Be("Offset:Offset out of range:OFFSET");
        Call(assembly, "LevelAbove").Should().Be("Level:The value must be between 0 and 100.:Contract.Range");
        Call(assembly, "PriceAbove").Should().Be("Price:The value must be between 0 and 50.:Contract.Range");
    }

    /// <summary>GIVEN each compare operator WHEN property values are bound THEN the right side fails.</summary>
    [Fact]
    public void Compare_ShouldEvaluateEveryOperator()
    {
        var run = ContractGeneratorHarness.Run(CompareSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        var assembly = run.Emit();

        Call(assembly, "Equal", true).Should().Be("ok");
        Call(assembly, "EqualBothNull").Should().Be("ok");
        Call(assembly, "Equal", false).Should().Be("Value:The value must be equal to 'Other'.:Contract.Compare");
        Call(assembly, "NotEqual", 1, 2).Should().Be("ok");
        Call(assembly, "NotEqual", 1, 1).Should().Be("Value:The value must not be equal to 'Other'.:Contract.Compare");
        Call(assembly, "LessThan", 4, 5).Should().Be("ok");
        Call(assembly, "LessThan", 5, 5).Should().Be("Value:The value must be less than 'Other'.:Contract.Compare");
        Call(assembly, "LessThanOrEqual", 5, 5).Should().Be("ok");
        Call(assembly, "LessThanOrEqual", 6, 5).Should().Be("Value:The value must be less than or equal to 'Other'.:Contract.Compare");
        Call(assembly, "GreaterThan", 6, 5).Should().Be("ok");
        Call(assembly, "GreaterThan", 5, 5).Should().Be("Value:The value must be greater than 'Other'.:Contract.Compare");
        Call(assembly, "GreaterThanOrEqual", 5, 5).Should().Be("ok");
        Call(assembly, "GreaterThanOrEqual", 4, 5).Should().Be("Value:The value must be greater than or equal to 'Other'.:Contract.Compare");
    }

    /// <summary>GIVEN custom rules WHEN they fail or return null THEN messages and codes resolve.</summary>
    [Fact]
    public void CustomRules_ShouldUseRuleMessageFallbackAndDefaults()
    {
        var run = ContractGeneratorHarness.Run(RuleSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        var assembly = run.Emit();

        Call(assembly, "Valid").Should().Be("ok");
        Call(assembly, "RuleMessage").Should().Be("Text:digits are not allowed:Contract.Rule");
        Call(assembly, "FallbackAndDefault").Should()
            .Be("Other:The value is invalid.:Contract.Rule|Value:fallback msg:CUSTOM");
    }

    /// <summary>GIVEN non-partial, empty, struct and internal contracts WHEN generated THEN they validate.</summary>
    [Fact]
    public void Contracts_ShouldSupportNonPartialEmptyStructAndInternalShapes()
    {
        var run = ContractGeneratorHarness.Run(SimpleContractSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        var assembly = run.Emit();

        Call(assembly, "NotPartialInvalid").Should().Be("Name:A value is required.:Contract.Required");
        Call(assembly, "Empty").Should().Be("ok");
        Call(assembly, "EmptyStructOk").Should().Be("ok");
        Call(assembly, "InternalInvalid").Should().Be("Name:A value is required.:Contract.Required");
    }

    /// <summary>GIVEN a contract in the global namespace WHEN generated THEN the validator is usable.</summary>
    [Fact]
    public void GlobalNamespaceContract_ShouldGenerateValidator()
    {
        var run = ContractGeneratorHarness.Run(GlobalNamespaceSource);
        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.Sources.Should().ContainSingle(source => source.HintName == "GlobalContractValidator.g.cs");
        var assembly = run.Emit();

        ContractGeneratorHarness.Invoke(assembly, "GlobalProbe", "Validate")
            .Should().Be("Name:A value is required.:Contract.Required");
    }

    private static object? Call(Assembly assembly, string methodName, params object?[] arguments)
        => ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", methodName, arguments);
}
