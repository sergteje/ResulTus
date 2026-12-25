// The API-compatibility contract, per shipped assembly: the current surface resolved from the
// builds this run loads MUST equal the checked-in snapshot line by line. A public-member change
// (added, removed, re-signed, re-named) fails the suite until it is deliberately reviewed and
// the snapshot regenerated per the versioning strategy in `odd/specs/versioning.md`.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ResulTus.ApiSurface;
using Xunit;

namespace ResulTus.ApiCompat.Tests;

public class ApiCompatTests
{
    private sealed class Fixture
    {
        public static void Arrays(List<int>[] values, List<string>[,] matrix) { }

        public event Action Changed { add { } remove { } }

        public int this[int index] => index;

        public int Value { get; private set; }

        public void Run() { }

        public void Run<T>() { }

        public void Run<T, U>() { }

        public void Configure<T>(int limit = 42) where T : class, IDisposable, new() { }
    }

    /// <summary>Removing any one arity must identify exactly the missing signature.</summary>
    [Fact]
    public void GenericOverloads_ShouldRemainDistinct()
    {
        var lines = Surface.MemberLines(typeof(Fixture)).Where(line => line.Contains(".Run")).ToArray();
        Assert.Equal(3, lines.Length);
        foreach (var signature in new[] { ".Run()", ".Run<T>()", ".Run<T, U>()" })
        {
            var removed = Assert.Single(lines, line => line.Contains(signature, StringComparison.Ordinal));
            var remaining = lines.Where(line => line != removed).ToArray();
            Assert.Equal(removed, Assert.Single(Surface.Difference(lines, remaining)));
            Assert.Empty(Surface.Difference(remaining, lines));
        }
    }

    /// <summary>Repeated entries must not disappear during comparison.</summary>
    [Fact]
    public void Difference_ShouldPreserveMultiplicity()
    {
        Assert.Equal("Run", Assert.Single(Surface.Difference(["Run", "Run"], ["Run"])));
        Assert.Empty(Surface.Difference(["Run"], ["Run", "Run"]));
    }

    /// <summary>Record runtime constraints and defaults while excluding non-public accessors.</summary>
    [Fact]
    public void Metadata_ShouldDescribeTheCallableContract()
    {
        var lines = Surface.MemberLines(typeof(Fixture)).ToArray();
        Assert.Contains(lines, line => line.EndsWith(".Value { get; }", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.EndsWith(
            ".Configure<T>(System.Int32 limit = 42) -> System.Void where T : class, System.IDisposable, new()",
            StringComparison.Ordinal));
    }

    /// <summary>Check all contract files, including deleted and stale entries.</summary>
    [Fact]
    public void SnapshotInventory_ShouldMatchShippedAssemblies()
    {
        var actual = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "PublicApi"), "*.txt")
            .Select(path => Path.GetFileNameWithoutExtension(path));
        Assert.Equal(ShippedAssemblies.Names.OrderBy(name => name, StringComparer.Ordinal),
            actual.OrderBy(name => name, StringComparer.Ordinal));
    }

    /// <summary>Static methods, array ranks, event delegates and indexer parameters are observable.</summary>
    [Fact]
    public void MemberMetadata_ShouldDistinguishShapes()
    {
        var lines = Surface.MemberLines(typeof(Fixture)).ToArray();
        Assert.Contains(lines, line => line.StartsWith("M: static ", StringComparison.Ordinal)
            && line.Contains(".Arrays(System.Collections.Generic.List<System.Int32>[] values, System.Collections.Generic.List<System.String>[,] matrix)", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("E: System.Action ", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains(".Item[System.Int32 index]", StringComparison.Ordinal));
    }

    public static IEnumerable<object[]> SnapshotNames()
        => ShippedAssemblies.Names.Select(static name => new object[] { name });

    [Theory]
    [MemberData(nameof(SnapshotNames))]
    public void PublicSurface_ShouldMatchTheSnapshot(string assemblyName)
    {
        var snapshotFile = Path.Combine(AppContext.BaseDirectory, "PublicApi", $"{assemblyName}.txt");
        var snapshotLines = File.ReadAllLines(snapshotFile)
            .Where(static line => line.Length > 0)
            .ToArray();

        var currentLines = Surface.Lines(ShippedAssemblies.Resolve(assemblyName));

        var missing = Surface.Difference(currentLines, snapshotLines);
        var unexpected = Surface.Difference(snapshotLines, currentLines);

        if (missing.Length == 0 && unexpected.Length == 0)
        {
            return;
        }

        var report = string.Join(
            Environment.NewLine,
            missing.Select(static line => $"    + {line}")
                .Concat(unexpected.Select(static line => $"    - {line}")));

        Assert.Fail(string.Concat(
            $"the public surface of {assemblyName} changed; review it against the versioning"
            + " strategy (odd/specs/versioning.md), regenerate the snapshot"
            + " (dotnet run --project scripts/ApiSnapshot -- --write), and include the snapshot"
            + " diff in the change's commit",
            Environment.NewLine,
            report));
    }
}
