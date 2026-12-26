// Copyright (c) ResulTus. All rights reserved.

using System.ComponentModel.DataAnnotations;

namespace ResulTus.Validation.Tests;

/// <summary>Acceptance tests for opt-in property-only DataAnnotations validation.</summary>
public class SelectiveDataAnnotationsTests
{
    /// <summary>GIVEN an invalid unselected property, WHEN only a valid property is selected, THEN preserve the instance.</summary>
    [Fact]
    public void ValidSelection_ShouldReturnSameInstance()
    {
        var person = new AnnotatedPerson { Name = "Ada", Age = 10 };

        var (isSuccess, value, errors) = person.ValidateAnnotationProperties(nameof(AnnotatedPerson.Name));

        isSuccess.Should().BeTrue();
        value.Should().BeSameAs(person);
        errors.Should().BeNull();
        person.ValidateAnnotations().IsFailure.Should().BeTrue();
    }

    /// <summary>GIVEN invalid properties, WHEN selected in reverse order, THEN keep the supplied order and ignore others.</summary>
    [Fact]
    public void InvalidSelection_ShouldPreserveRequestedOrder()
    {
        var person = new AnnotatedPerson { Name = null, Age = 10, Email = "invalid" };

        var (isSuccess, _, errors) = person.ValidateAnnotationProperties(nameof(AnnotatedPerson.Age), nameof(AnnotatedPerson.Name));

        isSuccess.Should().BeFalse();
        errors!.Issues.Select(issue => issue.Field).Should().Equal("Age", "Name");
        errors.Issues.Should().OnlyContain(issue => !string.IsNullOrWhiteSpace(issue.Message));
    }

    /// <summary>GIVEN a runtime derived type, WHEN its inherited and derived properties are selected, THEN both are validated.</summary>
    [Fact]
    public void RuntimeType_ShouldUseInheritedAndDerivedProperties()
    {
        BaseModel model = new DerivedModel();

        var (_, _, errors) = model.ValidateAnnotationProperties(nameof(BaseModel.Name), nameof(DerivedModel.Code));

        errors!.Issues.Select(issue => issue.Field).Should().Equal("Name", "Code");
    }

    /// <summary>GIVEN an invalid selected Compare rule, WHEN validating its property, THEN it reads the full instance.</summary>
    [Fact]
    public void SelectedCompareRule_ShouldUseFullInstance()
    {
        var model = new CrossPropertyModel { Password = "secret", Confirmation = "different" };

        var (isSuccess, _, errors) = model.ValidateAnnotationProperties(nameof(CrossPropertyModel.Confirmation));

        isSuccess.Should().BeFalse();
        errors!.Issues.Select(issue => issue.Field).Should().Equal(nameof(CrossPropertyModel.Confirmation));
        model.ValidateAnnotationProperties(nameof(CrossPropertyModel.Password)).IsSuccess.Should().BeTrue();
        model.ValidateAnnotations().IsFailure.Should().BeTrue();
    }

    /// <summary>GIVEN object-level rules, WHEN selecting a valid property, THEN type attributes and IValidatableObject are not run.</summary>
    [Fact]
    public void ObjectLevelRules_ShouldBeExcluded()
    {
        var objectLevel = new ObjectLevelModel { Value = "valid" };
        var validatable = new NoMessageModel { Value = "valid" };

        objectLevel.ValidateAnnotationProperties(nameof(ObjectLevelModel.Value)).IsSuccess.Should().BeTrue();
        validatable.ValidateAnnotationProperties(nameof(NoMessageModel.Value)).IsSuccess.Should().BeTrue();
        objectLevel.ValidateAnnotations().IsFailure.Should().BeTrue();
        validatable.ValidateAnnotations().IsFailure.Should().BeTrue();
    }

    /// <summary>GIVEN an attribute returning an issue without member names, WHEN selected, THEN attribute it to the selected property.</summary>
    [Fact]
    public void MissingMemberNames_ShouldUseSelectedProperty()
    {
        var (_, _, errors) = new CustomPropertyModel().ValidateAnnotationProperties(nameof(CustomPropertyModel.Value));

        errors!.Issues.Should().Equal(new ValidationIssue(nameof(CustomPropertyModel.Value), "Invalid property."));
    }

    /// <summary>GIVEN a rule reporting multiple members, WHEN selected, THEN preserve explicit fields and duplicates.</summary>
    [Fact]
    public void ExplicitMemberNames_ShouldPreserveOrderAndDuplicates()
    {
        var (_, _, errors) = new CustomPropertyModel().ValidateAnnotationProperties(nameof(CustomPropertyModel.Other));

        errors!.Issues.Select(issue => issue.Field).Should().Equal("First", "Second", "First");
    }

    /// <summary>GIVEN an invalid selection after a valid name, WHEN called, THEN reject before evaluating any property.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("value")]
    [InlineData("Value.Unknown")]
    [InlineData("Value[0]")]
    [InlineData("Item")]
    [InlineData("StaticValue")]
    [InlineData("WriteOnly")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Value")]
    [InlineData(null)]
    public void InvalidSelection_ShouldThrowBeforeAnyPropertyRead(string? invalid)
    {
        var model = new ReadProbeModel();
        var act = () => model.ValidateAnnotationProperties(nameof(ReadProbeModel.Value), invalid!);

        act.Should().Throw<ArgumentException>().WithParameterName("propertyNames");
        model.Reads.Should().Be(0);
    }

    /// <summary>GIVEN an empty selection, WHEN called, THEN reject rather than silently reporting success.</summary>
    [Fact]
    public void EmptySelection_ShouldThrow()
    {
        var act = () => new AnnotatedPerson().ValidateAnnotationProperties();

        act.Should().Throw<ArgumentException>().WithParameterName("propertyNames");
    }

    /// <summary>GIVEN null arguments, WHEN called, THEN reject them explicitly.</summary>
    [Fact]
    public void NullArguments_ShouldThrow()
    {
        AnnotatedPerson? person = null;
        var nullInstance = () => person!.ValidateAnnotationProperties(nameof(AnnotatedPerson.Name));
        var nullSelection = () => new AnnotatedPerson().ValidateAnnotationProperties(null!);

        nullInstance.Should().Throw<ArgumentNullException>().WithParameterName("instance");
        nullSelection.Should().Throw<ArgumentNullException>().WithParameterName("propertyNames");
    }

    private class BaseModel
    {
        [Required]
        public string? Name { get; set; }
    }

    private sealed class DerivedModel : BaseModel
    {
        [Required]
        public string? Code { get; set; }
    }

    private sealed class CrossPropertyModel
    {
        public string? Password { get; set; }

        [Compare(nameof(Password))]
        public string? Confirmation { get; set; }
    }

    private sealed class CustomPropertyModel
    {
        [NoMemberNames]
        public string? Value { get; set; }

        [ExplicitMembers]
        public string? Other { get; set; }
    }

    [AttributeUsage(AttributeTargets.Property)]
    private sealed class ExplicitMembersAttribute : ValidationAttribute
    {
        public ExplicitMembersAttribute() { }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
            => new ValidationResult("Invalid members.", ["First", "Second", "First"]);
    }

    [AttributeUsage(AttributeTargets.Property)]
    private sealed class NoMemberNamesAttribute : ValidationAttribute
    {
        public NoMemberNamesAttribute() { }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
            => new ValidationResult("Invalid property.");
    }

    private sealed class ReadProbeModel
    {
        public int Reads { get; private set; }

        [Required]
        public string? Value
        {
            get
            {
                Reads++;
                return null;
            }
        }

        public string this[int index] => index.ToString();
        public static string StaticValue => "static";
        public string? WriteOnly { set { } }
    }
}
