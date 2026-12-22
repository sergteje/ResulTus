// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow.Tests;

/// <summary>Construction, copying and ordering rules of <see cref="WorkflowError"/>.</summary>
public class WorkflowErrorTests
{
    /// <summary>GIVEN only a primary error WHEN constructed THEN compensations are empty and absent.</summary>
    [Fact]
    public void Constructor_ShouldExposeErrorAndNoCompensationsByDefault()
    {
        var primary = Error.Failure("PRIMARY");

        var workflowError = new WorkflowError(primary);

        workflowError.Error.Should().Be(primary);
        workflowError.CompensationErrors.Should().BeEmpty();
        workflowError.HasCompensationErrors.Should().BeFalse();
    }

    /// <summary>GIVEN a null compensations argument WHEN constructed THEN the list is empty.</summary>
    [Fact]
    public void Constructor_ShouldTreatNullCompensationsAsEmpty()
    {
        var workflowError = new WorkflowError(Error.Failure("PRIMARY"), compensationErrors: null);

        workflowError.CompensationErrors.Should().BeEmpty();
        workflowError.HasCompensationErrors.Should().BeFalse();
    }

    /// <summary>GIVEN a mutable error list WHEN the source changes THEN the workflow error keeps its copy and order.</summary>
    [Fact]
    public void Constructor_ShouldCopyCompensationsPreservingOrder()
    {
        var first = Error.Failure("FIRST");
        var second = Error.Failure("SECOND");
        var source = new List<Error> { first, second };

        var workflowError = new WorkflowError(Error.Failure("PRIMARY"), source);
        source.Add(Error.Failure("LATER"));
        source[0] = Error.Failure("MUTATED");

        workflowError.CompensationErrors.Should().Equal(first, second);
        workflowError.HasCompensationErrors.Should().BeTrue();
    }
}
