// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.SourceGenerators.Tests;

/// <summary>
/// Tests that the generated part merges with every type kind the attribute accepts, and with the
/// nesting and generic shapes a real domain type uses.
/// </summary>
public class TypeKindTests
{
    /// <summary>
    /// Given an annotated type inside a partial interface, both generated parts reopen
    /// the interface, not a class with the same name.
    /// </summary>
    [Fact]
    public void InterfaceContainers_ShouldCompileFactoriesAndCatalogs()
    {
        const string Source = """
            using ResulTus;
            namespace Sample;

            public partial interface IDomain
            {
                [ResultErrors]
                public static partial class Errors
                {
                    [ErrorFactory("BAD", ErrorType.Failure, "Bad")]
                    public static partial Error Bad();
                }
            }

            public partial interface IDomain<T>
            {
                [ResultErrors]
                public static partial class Errors
                {
                    [ErrorFactory("GENERIC", ErrorType.Failure, "Generic")]
                    public static partial Error Bad();
                }
            }

            public static class Consumer
            {
                public const string All = IDomain.Errors.BadCode + IDomain<int>.Errors.BadCode;
            }
            """;

        var run = GeneratorHarness.Run(Source);

        run.ShouldCompile();
        run.Sources.Should().HaveCount(4).And.OnlyHaveUniqueItems(source => source.HintName);
        var consumer = run.Compilation.GetTypeByMetadataName("Sample.Consumer")!;
        var field = (IFieldSymbol)consumer.GetMembers("All")[0];
        field.ConstantValue.Should().Be("BADGENERIC");
        run.InvokeError("Sample.IDomain+Errors", "Bad").Code.Should().Be("BAD");
    }

    /// <summary>
    /// Given same-named containers of different arity, both factories and catalogs must compile.
    /// </summary>
    [Fact]
    public void ContainerArity_ShouldDistinguishEveryLevelOfTheHint()
    {
        const string Source = """
            using ResulTus;
            namespace Sample;

            [ResultErrors]
            public static partial class Errors
            {
                [ErrorFactory("A", ErrorType.Failure, "A")]
                public static partial Error Bad();
            }

            [ResultErrors]
            public static partial class Errors<T>
            {
                [ErrorFactory("B", ErrorType.Failure, "B")]
                public static partial Error Bad();
            }

            public partial class Outer
            {
                [ResultErrors]
                public static partial class Inner
                {
                    [ErrorFactory("C", ErrorType.Failure, "C")]
                    public static partial Error Bad();
                }
            }

            public partial class Outer<T>
            {
                [ResultErrors]
                public static partial class Inner
                {
                    [ErrorFactory("D", ErrorType.Failure, "D")]
                    public static partial Error Bad();
                }
            }

            public static class Consumer
            {
                public const string All = Errors.BadCode + Errors<int>.BadCode
                    + Outer.Inner.BadCode + Outer<int>.Inner.BadCode;
            }
            """;

        var run = GeneratorHarness.Run(Source);

        run.ShouldCompile();
        run.Sources.Should().HaveCount(8).And.OnlyHaveUniqueItems(source => source.HintName);
        var consumer = run.Compilation.GetTypeByMetadataName("Sample.Consumer")!;
        var field = (IFieldSymbol)consumer.GetMembers("All")[0];
        field.ConstantValue.Should().Be("ABCD");
    }

    /// <summary>
    /// GIVEN a <c>[ResultErrors]</c> type declared as a class, a static class, a struct, a record or
    /// a record struct
    /// WHEN the generator runs
    /// THEN the generated part MUST merge with it and the factory MUST run, because the generator
    /// has no reason to care which kind it is completing.
    /// </summary>
    /// <param name="declaration">The type declaration, without the name.</param>
    [Theory]
    [InlineData("public partial class")]
    [InlineData("public static partial class")]
    [InlineData("public partial struct")]
    [InlineData("public partial record")]
    [InlineData("public partial record struct")]
    public void EveryTypeKind_ShouldCompileAndRun(string declaration)
    {
        var source = $$"""
            using System;
            using ResulTus;

            namespace Sample;

            [ResultErrors]
            {{declaration}} Errors
            {
                [ErrorFactory("KIND", ErrorType.Failure, "boom")]
                public static partial Error Fail();
            }
            """;

        var error = GeneratorHarness.Run(source).InvokeError("Sample.Errors", "Fail");

        error.Code.Should().Be("KIND");
        error.Type.Should().Be(ErrorType.Failure);
        error.Message.Should().Be("boom");
    }

    /// <summary>
    /// GIVEN a <c>[ResultErrors]</c> type nested inside another partial type
    /// WHEN the generator runs
    /// THEN the generated part MUST reopen the whole nesting, because a nested type cannot be
    /// declared outside its container.
    /// </summary>
    [Fact]
    public void NestedType_ShouldReopenItsContainers()
    {
        const string Source = """
            using System;
            using ResulTus;

            namespace Sample;

            public static partial class Outer
            {
                [ResultErrors]
                public static partial class Inner
                {
                    [ErrorFactory("INNER", ErrorType.Conflict, "inner")]
                    public static partial Error Conflict();
                }
            }
            """;

        var run = GeneratorHarness.Run(Source);

        run.Text.Should().Contain("partial class Outer");
        run.Text.Should().Contain("partial class Inner");
        run.InvokeError("Sample.Outer+Inner", "Conflict").Code.Should().Be("INNER");
    }

    /// <summary>
    /// GIVEN a generic <c>[ResultErrors]</c> type whose factory takes a type parameter
    /// WHEN the generator runs
    /// THEN the generated part MUST repeat the type parameter list, because a partial declaration
    /// without it would be a different type.
    /// </summary>
    [Fact]
    public void GenericType_ShouldRepeatItsTypeParameters()
    {
        const string Source = """
            using System;
            using ResulTus;

            namespace Sample;

            [ResultErrors]
            public static partial class Errors<T>
            {
                [ErrorFactory("GENERIC", ErrorType.Unexpected, "value {value}")]
                public static partial Error Unexpected(T value);
            }
            """;

        var run = GeneratorHarness.Run(Source);

        run.Text.Should().Contain("partial class Errors<T>");
        run.ShouldCompile();
    }

    /// <summary>
    /// GIVEN a type in the global namespace
    /// WHEN the generator runs
    /// THEN the generated file MUST NOT wrap itself in a namespace block, because that would put
    /// the second part somewhere the first one is not.
    /// </summary>
    [Fact]
    public void GlobalNamespace_ShouldNotEmitANamespaceBlock()
    {
        const string Source = """
            using System;
            using ResulTus;

            [ResultErrors]
            public static partial class GlobalErrors
            {
                [ErrorFactory("GLOBAL", ErrorType.Failure, "global")]
                public static partial Error Fail();
            }
            """;

        var run = GeneratorHarness.Run(Source);

        run.Text.Should().NotContain("namespace");
        run.InvokeError("GlobalErrors", "Fail").Code.Should().Be("GLOBAL");
    }
}
