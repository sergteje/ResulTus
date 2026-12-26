// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mediator.Tests;

/// <summary>
/// Runtime surface contract: the behavior attribute exposes the order it was constructed with.
/// </summary>
public class RuntimeSurfaceTests
{
    /// <summary>
    /// GIVEN a pipeline behavior attribute built with an order
    /// WHEN its property is read
    /// THEN it returns that order.
    /// </summary>
    [Fact]
    public void PipelineBehaviorAttribute_ShouldExposeTheOrderItWasGiven()
    {
        new PipelineBehaviorAttribute(7).Order.Should().Be(7);
        new PipelineBehaviorAttribute(-2).Order.Should().Be(-2);
        new HandlerDecoratorAttribute().Order.Should().Be(0);
        new HandlerDecoratorAttribute(3).Order.Should().Be(3);
        new HandlerDecoratorAttribute(-1).Order.Should().Be(-1);
    }
    /// <summary>The filter retains the marker and explicit or default inclusion selection.</summary>
    [Fact]
    public void PipelineFilterAttribute_ShouldExposeMarkerAndInclusion()
    {
        var included = new PipelineFilterAttribute(typeof(string));
        included.Marker.Should().Be(typeof(string));
        included.Include.Should().BeTrue();
        var excluded = new PipelineFilterAttribute(typeof(int), include: false);
        excluded.Marker.Should().Be(typeof(int));
        excluded.Include.Should().BeFalse();
    }

    /// <summary>Invalid runtime construction rejects a null marker.</summary>
    [Fact]
    public void PipelineFilterAttribute_ShouldRejectNullMarker()
    {
        Action construct = () => _ = new PipelineFilterAttribute(null!);
        construct.Should().Throw<ArgumentNullException>().WithParameterName("marker");
    }
}
