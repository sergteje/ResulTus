// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.SourceGenerators.Tests;

/// <summary>Contracts for the opt-in scoped error metadata catalog.</summary>
public class ErrorCatalogTests
{
    /// <summary>GIVEN separate opted-in factories, WHEN queried, THEN code and category are scoped and ordered.</summary>
    [Fact]
    public void Catalog_ShouldExposeOnlyOrderedScopedMetadataAndOrdinalLookup()
    {
        const string source = """
            using ResulTus;
            using ResulTus.SourceGenerators;

            [ResultErrors, GenerateErrorCatalog]
            public static partial class FirstErrors
            {
                [ErrorFactory("Z", ErrorType.Validation, "Unlisted template {id}")]
                public static partial Error Last(int id);

                [ErrorFactory("A\\\"B", ErrorType.NotFound, "Unlisted template")]
                public static partial Error First();

                [ErrorFactory("A\\\"B", ErrorType.NotFound, "Another template {id}")]
                public static partial Error First(int id);

                public static Error Probe()
                {
                    if (ErrorCatalog.Entries.Count != 2
                        || ErrorCatalog.Entries is not global::System.Collections.Generic.IList<ErrorCatalog.ErrorMetadata> { IsReadOnly: true }
                        || ErrorCatalog.Entries[0].Code != "A\\\"B"
                        || ErrorCatalog.Entries[1].Code != "Z"
                        || !ErrorCatalog.TryGet("A\\\"B", out var found)
                        || found.Type != ErrorType.NotFound
                        || ErrorCatalog.TryGet("a\\\"B", out _)
                        || ErrorCatalog.TryGet(null, out _)
                        || ErrorCatalog.TryGet("missing", out _)
                        || !SecondErrors.ErrorCatalog.TryGet("A\\\"B", out var other)
                        || other.Type != ErrorType.Validation)
                        return Error.Validation("CATALOG_FAILED");

                    return Error.None;
                }
            }

            [ResultErrors, GenerateErrorCatalog]
            public static partial class SecondErrors
            {
                [ErrorFactory("A\\\"B", ErrorType.Validation, null)]
                public static partial Error Different();
            }
            """;

        var run = GeneratorHarness.Run(source, includeCatalog: true);

        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.InvokeError("FirstErrors", "Probe").Should().Be(Error.None);
        var catalogs = run.Sources.Where(item => item.HintName.EndsWith(".ErrorCatalog.g.cs", StringComparison.Ordinal)).ToArray();
        catalogs.Should().HaveCount(2);
        foreach (var catalog in catalogs)
        {
            catalog.Text.Should().NotContain("Unlisted template");
            catalog.Text.Should().NotContain("Another template");
            catalog.Text.Should().NotContain("Error.NotFound(");
        }

        GeneratorHarness.Run(source, includeCatalog: true).Sources.Should().BeEquivalentTo(run.Sources);
    }

    /// <summary>GIVEN an existing factory, WHEN the optional generator is loaded, THEN its legacy files stay unchanged.</summary>
    [Fact]
    public void Catalog_ShouldPreserveLegacyOutputsWhenNotOptedIn()
    {
        const string source = """
            using ResulTus;
            [ResultErrors]
            public static partial class LegacyErrors
            {
                [ErrorFactory("LEGACY", ErrorType.Validation, "Legacy")]
                public static partial Error Invalid();
            }
            """;

        var legacy = GeneratorHarness.Run(source);
        var withCatalog = GeneratorHarness.Run(source, includeCatalog: true);

        withCatalog.ShouldCompile();
        withCatalog.Diagnostics.Should().BeEquivalentTo(legacy.Diagnostics);
        withCatalog.Sources.Where(item => !item.HintName.EndsWith("GenerateErrorCatalogAttribute.g.cs", StringComparison.Ordinal))
            .Should().BeEquivalentTo(legacy.Sources);
    }

    /// <summary>GIVEN a nested generic factory and an empty catalog, WHEN compiled, THEN both are usable.</summary>
    [Fact]
    public void Catalog_ShouldSupportNestedGenericFactoryAndEmptyCatalog()
    {
        const string source = """
            using ResulTus;
            using ResulTus.SourceGenerators;

            public partial class Outer<T> where T : class
            {
                [ResultErrors, GenerateErrorCatalog]
                public static partial class Errors
                {
                    [ErrorFactory("NESTED", ErrorType.Validation, null)]
                    public static partial Error Invalid();
                }
            }

            [ResultErrors, GenerateErrorCatalog]
            public static partial class EmptyErrors
            {
                public static Error Probe() =>
                    ErrorCatalog.Entries.Count == 0
                    && !ErrorCatalog.TryGet("missing", out _)
                    && Outer<string>.Errors.ErrorCatalog.TryGet("NESTED", out var found)
                    && found.Type == ErrorType.Validation
                        ? Error.None
                        : Error.Validation("CATALOG_FAILED");
            }
            """;

        var run = GeneratorHarness.Run(source, includeCatalog: true);

        run.Diagnostics.Should().BeEmpty();
        run.InvokeError("EmptyErrors", "Probe").Should().Be(Error.None);
        run.Sources.Where(item => item.HintName.EndsWith(".ErrorCatalog.g.cs", StringComparison.Ordinal))
            .Should().HaveCount(2);
    }

    /// <summary>GIVEN same-code overloads with differing categories, WHEN opted in, THEN the catalog reports a conflict.</summary>
    [Fact]
    public void Catalog_ShouldDiagnoseConflictingTypeOnlyWhenOptedIn()
    {
        const string source = """
            using ResulTus;
            using ResulTus.SourceGenerators;

            [ResultErrors, GenerateErrorCatalog]
            public static partial class Errors
            {
                [ErrorFactory("SAME", ErrorType.Validation, null)]
                public static partial Error Invalid(int id);

                [ErrorFactory("SAME", ErrorType.NotFound, null)]
                public static partial Error Invalid(string id);
            }
            """;

        var run = GeneratorHarness.Run(source, includeCatalog: true);

        run.Diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "RESULTGEN005");
        run.Sources.Should().NotContain(item => item.HintName.EndsWith(".ErrorCatalog.g.cs", StringComparison.Ordinal));
        var legacy = GeneratorHarness.Run(source.Replace("using ResulTus.SourceGenerators;", string.Empty, StringComparison.Ordinal)
            .Replace(", GenerateErrorCatalog", string.Empty, StringComparison.Ordinal));
        legacy.ShouldCompile();
        legacy.Diagnostics.Should().BeEmpty();
    }

    /// <summary>GIVEN a reserved member name, WHEN opted in, THEN the catalog reports the collision.</summary>
    [Fact]
    public void Catalog_ShouldDiagnoseReservedNameCollision()
    {
        const string source = """
            using ResulTus;
            using ResulTus.SourceGenerators;

            [ResultErrors, GenerateErrorCatalog]
            public static partial class Errors
            {
                public static int ErrorCatalog => 42;
            }
            """;

        var run = GeneratorHarness.Run(source, includeCatalog: true);

        run.Diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "RESULTGEN006");
        run.Sources.Should().NotContain(item => item.HintName.EndsWith(".ErrorCatalog.g.cs", StringComparison.Ordinal));
    }
}
