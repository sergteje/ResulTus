// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.AspNetCore;

/// <summary>Wraps already-selected items and caller-supplied cursor pagination metadata.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <remarks>
/// This response does not query, count, enumerate or copy its items, or create or interpret
/// cursor tokens. The caller owns consistency of the metadata and the supplied list.
/// </remarks>
public sealed class CursorPageResponse<T>
{
    /// <summary>Creates a cursor page from an already-selected list and continuation token.</summary>
    /// <param name="items">The already-selected items, in the intended response order.</param>
    /// <param name="size">The requested positive page size.</param>
    /// <param name="nextCursor">An opaque non-blank continuation token, or <c>null</c> if there is no next page.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> is not positive.</exception>
    /// <exception cref="ArgumentException"><paramref name="nextCursor"/> is empty or consists only of white space.</exception>
    public CursorPageResponse(IReadOnlyList<T> items, int size, string? nextCursor = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        if (nextCursor is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(nextCursor);
        }

        Items = items;
        Size = size;
        NextCursor = nextCursor;
    }

    /// <summary>Gets the supplied list of already-selected items.</summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>Gets the requested page size, which may exceed the number of items returned.</summary>
    public int Size { get; }

    /// <summary>Gets the opaque continuation token, or <c>null</c> if there is no next page.</summary>
    public string? NextCursor { get; }
}
