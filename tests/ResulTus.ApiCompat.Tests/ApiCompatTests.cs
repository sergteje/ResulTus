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
    private enum Original : byte { First = 1, Second = 2 }
    private enum Renumbered : byte { First = 2, Second = 1 }
    private enum Signed : long { Minimum = long.MinValue }
    private enum Unsigned : ulong { Maximum = ulong.MaxValue }

    [Fact]
    public void EnumValues_ShouldDetectRenumberingWithUnchangedNames()
    {
        static string[] Normalize(Type type) => Surface.MemberLines(type)
            .Select(line => line.Replace(type.FullName!, "Contract", StringComparison.Ordinal)).ToArray();

        var before = Normalize(typeof(Original));
        var after = Normalize(typeof(Renumbered));
        var removed = Surface.Difference(before, after);
        var added = Surface.Difference(after, before);

        Assert.Equal(2, removed.Length);
        Assert.Equal(2, added.Length);
        Assert.Contains("F: static Contract Contract.First = 1", removed);
        Assert.Contains("F: static Contract Contract.Second = 2", removed);
        Assert.Contains("F: static Contract Contract.First = 2", added);
        Assert.Contains("F: static Contract Contract.Second = 1", added);
        Assert.Contains("F: System.Byte Contract.value__", before);
    }

    [Fact]
    public void EnumValues_ShouldPreserveTheFullUnderlyingRange()
    {
        Assert.Contains(Surface.MemberLines(typeof(Signed)),
            line => line.EndsWith(".Minimum = -9223372036854775808", StringComparison.Ordinal));
        Assert.Contains(Surface.MemberLines(typeof(Unsigned)),
            line => line.EndsWith(".Maximum = 18446744073709551615", StringComparison.Ordinal));
    }

    private static class OriginalConstants
    {
        public const string Source = "ResulTus";
        public const int Limit = 42;
    }

    private static class ChangedConstants
    {
        public const string Source = "ResulTus.Other";
        public const int Limit = 43;
    }

    private static class RuntimeFields
    {
        public static readonly string Source = "ResulTus";
    }

    private static class TextConstants
    {
        public const string? Nothing = null;
        public const string NullText = "null";
        public const string Escaped = "line\n\"quoted\"";
        public const char Letter = 'x';
    }

    [Fact]
    public void LiteralValues_ShouldDetectChangedConstantsWithUnchangedNames()
    {
        static string[] Normalize(Type type) => Surface.MemberLines(type)
            .Select(line => line.Replace(type.FullName!, "Contract", StringComparison.Ordinal)).ToArray();

        var before = Normalize(typeof(OriginalConstants));
        var after = Normalize(typeof(ChangedConstants));

        Assert.Contains("F: static System.String Contract.Source = \"ResulTus\"", Surface.Difference(before, after));
        Assert.Contains("F: static System.Int32 Contract.Limit = 42", Surface.Difference(before, after));
        Assert.Contains("F: static System.String Contract.Source = \"ResulTus.Other\"", Surface.Difference(after, before));
        Assert.Contains("F: static System.Int32 Contract.Limit = 43", Surface.Difference(after, before));

        Assert.Contains("F: static System.String Contract.Source", Normalize(typeof(RuntimeFields)));
        Assert.DoesNotContain("F: static System.String Contract.Source", before);
    }

    [Fact]
    public void LiteralValues_ShouldPreserveNullAndEscapedText()
    {
        var lines = Surface.MemberLines(typeof(TextConstants)).ToArray();
        Assert.Contains(lines, line => line.EndsWith(".Nothing = null", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.EndsWith(".NullText = \"null\"", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.EndsWith(".Escaped = " +
            System.Text.Json.JsonSerializer.Serialize(TextConstants.Escaped), StringComparison.Ordinal));
        Assert.Contains(lines, line => line.EndsWith(".Letter = \"x\"", StringComparison.Ordinal));
    }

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

    private class Plain { }
    private abstract class Abstract { }
    private sealed class Sealed { }
    private interface IContract { }
    private class Implements : IContract { }
    private class Inherits : Plain { }

    private class Writable
    {
        public int Value { get; set; }
        public void Read(ref int value) { }
        public ref int Borrow(ref int value) => ref value;
    }

    private class InitOnly
    {
        public int Value { get; init; }
        public void Read(in int value) { }
        public ref readonly int Borrow(ref int value) => ref value;
    }

    private static string Fingerprint(Type type) => Surface.TypeLine(type)
        .Replace(type.FullName!, "Contract", StringComparison.Ordinal);

    /// <summary>Each isolated type edit must change the fingerprint, even with no member edits.</summary>
    [Fact]
    public void TypeMetadata_ShouldDetectContractChanges()
    {
        var plain = Fingerprint(typeof(Plain));
        foreach (var changed in new[] { typeof(Abstract), typeof(Sealed), typeof(Implements), typeof(Inherits) })
        {
            var next = Fingerprint(changed);
            Assert.NotEqual(plain, next);
            Assert.Equal(plain, Assert.Single(Surface.Difference([plain], [next])));
        }

        Assert.Contains("abstract class Contract", Fingerprint(typeof(Abstract)), StringComparison.Ordinal);
        Assert.Contains("sealed class Contract", Fingerprint(typeof(Sealed)), StringComparison.Ordinal);
        Assert.Contains(typeof(IContract).FullName!, Fingerprint(typeof(Implements)), StringComparison.Ordinal);
        Assert.Contains(typeof(Plain).FullName!, Fingerprint(typeof(Inherits)), StringComparison.Ordinal);
    }

    /// <summary>Setter mutability and by-reference direction are part of the callable contract.</summary>
    [Fact]
    public void MemberMetadata_ShouldDetectMutabilityAndByRefChanges()
    {
        static string[] Normalize(Type type) => Surface.MemberLines(type)
            .Select(line => line.Replace(type.FullName!, "Contract", StringComparison.Ordinal)).ToArray();

        var writable = Normalize(typeof(Writable));
        var initOnly = Normalize(typeof(InitOnly));

        var removed = Surface.Difference(writable, initOnly);
        var added = Surface.Difference(initOnly, writable);

        Assert.Equal(3, removed.Length);
        Assert.Equal(3, added.Length);
        Assert.Contains("P: System.Int32 Contract.Value { get; set; }", removed);
        Assert.Contains("P: System.Int32 Contract.Value { get; init; }", added);
        Assert.Contains("M: Contract.Read(ref System.Int32 value) -> System.Void", removed);
        Assert.Contains("M: Contract.Read(in System.Int32 value) -> System.Void", added);
        Assert.Contains("M: Contract.Borrow(ref System.Int32 value) -> ref System.Int32", removed);
        Assert.Contains("M: Contract.Borrow(ref System.Int32 value) -> ref readonly System.Int32", added);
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
