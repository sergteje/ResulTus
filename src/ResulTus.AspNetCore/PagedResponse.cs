// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.AspNetCore;

/// <summary>Wraps already-selected items and caller-supplied offset pagination metadata.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <remarks>
/// This response does not query, count, enumerate or copy its items. The caller owns the
/// consistency of the metadata and the lifetime and mutation of the supplied list.
/// </remarks>
public sealed class PagedResponse<T>
{
    /// <summary>Creates a page from an already-selected list and known metadata.</summary>
    /// <param name="items">The already-selected items, in the intended response order.</param>
    /// <param name="page">The one-based page number.</param>
    /// <param name="size">The requested positive page size.</param>
    /// <param name="total">The total number of matching items, or <c>null</c> if unknown.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="page"/> or <paramref name="size"/> is not positive, or
    /// <paramref name="total"/> is negative.
    /// </exception>
    public PagedResponse(IReadOnlyList<T> items, int page, int size, long? total = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(page);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        if (total is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(total));
        }

        Items = items;
        Page = page;
        Size = size;
        Total = total;
    }

    /// <summary>Gets the supplied list of already-selected items.</summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>Gets the one-based page number.</summary>
    public int Page { get; }

    /// <summary>Gets the requested page size, which may exceed the number of items returned.</summary>
    public int Size { get; }

    /// <summary>Gets the caller-supplied total, or <c>null</c> if unknown.</summary>
    public long? Total { get; }
}
