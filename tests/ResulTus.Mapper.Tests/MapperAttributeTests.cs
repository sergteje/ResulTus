// Copyright (c) ResulTus. All rights reserved.

using System.Reflection;

namespace ResulTus.Mapper.Tests;

/// <summary>Contracts of the runtime mapper attributes.</summary>
public class MapperAttributeTests
{
    /// <summary>GIVEN the attributes WHEN configured THEN every value is exposed.</summary>
    [Fact]
    public void Attributes_ShouldExposeTheirConfiguration()
    {
        new MapperAttribute().Should().NotBeNull();

        var property = new MapPropertyAttribute("FullName", "Name");
        property.Source.Should().Be("FullName");
        property.Target.Should().Be("Name");

        new MapIgnoreSourceAttribute("Secret").Member.Should().Be("Secret");
        new MapIgnoreTargetAttribute("Extra").Member.Should().Be("Extra");

        var condition = new MapConditionAttribute("Contact", "IncludeContact");
        condition.Target.Should().Be("Contact");
        condition.Condition.Should().Be("IncludeContact");

        new MapConverterAttribute().Should().NotBeNull();
        new MapSkipNullAttribute().Should().NotBeNull();
        new MapStrictSourceAttribute(true).Enabled.Should().BeTrue();
        new MapStrictSourceAttribute(false).Enabled.Should().BeFalse();
        new MapStrictTargetAttribute(true).Enabled.Should().BeTrue();
        new MapStrictTargetAttribute(false).Enabled.Should().BeFalse();
    }

    /// <summary>GIVEN attribute usages WHEN inspected THEN inheritance, multiplicity and targets match the contract.</summary>
    [Fact]
    public void Attributes_ShouldDeclareTheirUsage()
    {
        AssertUsage<MapperAttribute>(AttributeTargets.Class, allowMultiple: false);
        AssertUsage<MapPropertyAttribute>(AttributeTargets.Method, allowMultiple: true);
        AssertUsage<MapIgnoreSourceAttribute>(AttributeTargets.Method, allowMultiple: true);
        AssertUsage<MapIgnoreTargetAttribute>(AttributeTargets.Method, allowMultiple: true);
        AssertUsage<MapConditionAttribute>(AttributeTargets.Method, allowMultiple: true);
        AssertUsage<MapConverterAttribute>(AttributeTargets.Method, allowMultiple: false);
        AssertUsage<MapSkipNullAttribute>(AttributeTargets.Method, allowMultiple: false);
        AssertUsage<MapStrictSourceAttribute>(AttributeTargets.Class | AttributeTargets.Method, allowMultiple: false);
        AssertUsage<MapStrictTargetAttribute>(AttributeTargets.Class | AttributeTargets.Method, allowMultiple: false);
    }

    /// <summary>GIVEN invalid constructor arguments WHEN constructed THEN they throw.</summary>
    [Fact]
    public void Constructors_ShouldRejectInvalidArguments()
    {
        FluentActions.Invoking(() => new MapPropertyAttribute(" ", "Name"))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new MapPropertyAttribute("Name", null!))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new MapIgnoreSourceAttribute(""))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new MapIgnoreTargetAttribute(null!))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new MapConditionAttribute(" ", "Flag"))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new MapConditionAttribute("Contact", null!))
            .Should().Throw<ArgumentException>();
    }

    private static void AssertUsage<TAttribute>(AttributeTargets targets, bool allowMultiple)
        where TAttribute : Attribute
    {
        var usage = typeof(TAttribute).GetCustomAttribute<AttributeUsageAttribute>()!;
        usage.ValidOn.Should().Be(targets);
        usage.Inherited.Should().BeFalse();
        usage.AllowMultiple.Should().Be(allowMultiple);
    }
}
