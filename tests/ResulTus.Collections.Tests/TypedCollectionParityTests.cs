// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Collections.Tests;

/// <summary>Tests the typed collection inspection and partitioning operations.</summary>
public class TypedCollectionParityTests
{
    /// <summary>Every overload preserves order, duplicates and nullable payloads in exact arrays.</summary>
    [Fact]
    public void Partition_ShouldPreserveTypedValues()
    {
        var results = new[]
        {
            Result<string?, string?>.Success(null),
            Result<string?, string?>.Failure("bad"),
            Result<string?, string?>.Success("ok"),
            Result<string?, string?>.Failure(null),
            Result<string?, string?>.Success("ok"),
            Result<string?, string?>.Failure("bad"),
        };

        AssertPartition(results.Partition());
        AssertPartition(((IEnumerable<Result<string?, string?>>)results).Partition());
        AssertPartition(new IndexedOnly<Result<string?, string?>>(results).Partition());

        static void AssertPartition((string?[] Successes, string?[] Failures) partition)
        {
            Assert.Equal(new string?[] { null, "ok", "ok" }, partition.Successes);
            Assert.Equal(new string?[] { "bad", null, "bad" }, partition.Failures);
        }
    }

    /// <summary>An unknown-length sequence is consumed only once even when both buffers grow.</summary>
    [Fact]
    public void Partition_ShouldConsumeEnumerableOnce()
    {
        var enumerationCount = 0;
        var visited = 0;
        IEnumerable<Result<int, int>> Results()
        {
            Assert.Equal(1, ++enumerationCount);
            for (var index = 0; index < 2048; index++)
            {
                visited++;
                yield return index % 2 == 0 ? Result<int, int>.Success(index) : Result<int, int>.Failure(index);
            }
        }

        var partition = Results().Partition();
        Assert.Equal(2048, visited);
        Assert.Equal(Enumerable.Range(0, 1024).Select(index => index * 2), partition.Successes);
        Assert.Equal(Enumerable.Range(0, 1024).Select(index => index * 2 + 1), partition.Failures);
    }

    /// <summary>All empty overloads return an empty partition, no failure and a true universal predicate.</summary>
    [Fact]
    public void Empty_ShouldReturnNeutralOutcomes()
    {
        var results = Array.Empty<Result<int, string?>>();
        IEnumerable<Result<int, string?>> enumerable = results;
        IReadOnlyList<Result<int, string?>> list = new IndexedOnly<Result<int, string?>>(results);
        Assert.Empty(results.Partition().Successes);
        Assert.Empty(results.Partition().Failures);
        Assert.Empty(enumerable.Partition().Successes);
        Assert.Empty(enumerable.Partition().Failures);
        Assert.Empty(list.Partition().Successes);
        Assert.Empty(list.Partition().Failures);
        Assert.False(results.TryFirstFailure(out var arrayError));
        Assert.False(enumerable.TryFirstFailure(out var enumerableError));
        Assert.False(list.TryFirstFailure(out var listError));
        Assert.Null(arrayError);
        Assert.Null(enumerableError);
        Assert.Null(listError);
        Assert.True(results.AllSucceeded());
        Assert.True(enumerable.AllSucceeded());
        Assert.True(list.AllSucceeded());
    }

    /// <summary>Null is a valid typed failure and must not be mistaken for an absent failure.</summary>
    [Fact]
    public void Inspection_ShouldPreserveNullFailure()
    {
        var results = new[]
        {
            Result<int, string?>.Success(1),
            Result<int, string?>.Failure(null),
            Result<int, string?>.Failure("later"),
        };
        IEnumerable<Result<int, string?>> enumerable = results;
        IReadOnlyList<Result<int, string?>> list = new IndexedOnly<Result<int, string?>>(results);
        Assert.True(results.TryFirstFailure(out var arrayError));
        Assert.True(enumerable.TryFirstFailure(out var enumerableError));
        Assert.True(list.TryFirstFailure(out var listError));
        Assert.Null(arrayError);
        Assert.Null(enumerableError);
        Assert.Null(listError);
        Assert.False(results.AllSucceeded());
        Assert.False(enumerable.AllSucceeded());
        Assert.False(list.AllSucceeded());
    }

    /// <summary>Both inspection predicates stop at the first failed element and dispose their enumerator.</summary>
    [Fact]
    public void Inspection_ShouldShortCircuitAndDispose()
    {
        var disposals = 0;
        IEnumerable<Result<int, string>> Results()
        {
            try
            {
                yield return Result<int, string>.Success(1);
                yield return Result<int, string>.Failure("first");
                throw new InvalidOperationException("Inspected after failure.");
            }
            finally
            {
                disposals++;
            }
        }

        Assert.True(Results().TryFirstFailure(out var error));
        Assert.Equal("first", error);
        Assert.False(Results().AllSucceeded());
        Assert.Equal(2, disposals);
    }

    /// <summary>Successful sequences produce no failure, even for value-type errors.</summary>
    [Fact]
    public void Inspection_AllSuccessful_ShouldReturnNoFailure()
    {
        var results = new[] { Result<int, int>.Success(1), Result<int, int>.Success(2) };
        Assert.False(results.TryFirstFailure(out var error));
        Assert.Equal(0, error);
        Assert.True(results.AllSucceeded());
        var partition = results.Partition();
        Assert.Equal(new[] { 1, 2 }, partition.Successes);
        Assert.Empty(partition.Failures);
    }

    /// <summary>Null sources are rejected consistently across the overloads.</summary>
    [Fact]
    public void NullSources_ShouldThrow()
    {
        Result<int, string>[] array = null!;
        IEnumerable<Result<int, string>> enumerable = null!;
        IReadOnlyList<Result<int, string>> list = null!;
        Assert.Throws<ArgumentNullException>(() => array.Partition());
        Assert.Throws<ArgumentNullException>(() => enumerable.Partition());
        Assert.Throws<ArgumentNullException>(() => list.Partition());
        Assert.Throws<ArgumentNullException>(() => array.TryFirstFailure(out _));
        Assert.Throws<ArgumentNullException>(() => enumerable.TryFirstFailure(out _));
        Assert.Throws<ArgumentNullException>(() => list.TryFirstFailure(out _));
        Assert.Throws<ArgumentNullException>(() => array.AllSucceeded());
        Assert.Throws<ArgumentNullException>(() => enumerable.AllSucceeded());
        Assert.Throws<ArgumentNullException>(() => list.AllSucceeded());
    }

    private sealed class IndexedOnly<T>(T[] items) : IReadOnlyList<T>
    {
        public int Count => items.Length;

        public T this[int index] => items[index];

        public IEnumerator<T> GetEnumerator() => throw new InvalidOperationException("Enumeration is forbidden.");

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
