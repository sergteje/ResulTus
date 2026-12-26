// Copyright (c) ResulTus. All rights reserved.

using System.Collections;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ResulTus.AspNetCore.Tests;

/// <summary>Pagination wraps already-selected values and explicit metadata without executing a query.</summary>
public class PaginationTests
{
    /// <summary>GIVEN supplied rows and total WHEN wrapping THEN the exact values and metadata are retained.</summary>
    [Fact]
    public void Page_ShouldRetainRowsAndKnownTotal()
    {
        int[] rows = [1, 2];
        var page = new PagedResponse<int>(rows, page: 2, size: 2, total: 4294967296);

        ReferenceEquals(page.Items, rows).Should().BeTrue();
        page.Items.Should().Equal(1, 2);
        page.Page.Should().Be(2);
        page.Size.Should().Be(2);
        page.Total.Should().Be(4294967296);
    }

    /// <summary>GIVEN an empty page WHEN total is unknown or zero THEN those cases remain distinct.</summary>
    [Fact]
    public void Page_ShouldDistinguishUnknownAndZeroTotal()
    {
        var unknown = new PagedResponse<int>([], page: int.MaxValue, size: int.MaxValue);
        var known = new PagedResponse<int>([], page: 1, size: 1, total: 0);

        unknown.Items.Should().BeEmpty();
        unknown.Total.Should().BeNull();
        known.Items.Should().BeEmpty();
        known.Total.Should().Be(0);
    }

    /// <summary>GIVEN a list with inaccessible contents WHEN wrapping THEN neither count nor enumeration occurs.</summary>
    [Fact]
    public void Pagination_ShouldNotInspectTheCollection()
    {
        var rows = new UnreadableList();

        var page = new PagedResponse<int>(rows, page: 1, size: 10);
        var cursorPage = new CursorPageResponse<int>(rows, size: 10, nextCursor: "opaque");

        ReferenceEquals(page.Items, rows).Should().BeTrue();
        ReferenceEquals(cursorPage.Items, rows).Should().BeTrue();
    }

    /// <summary>GIVEN a cursor token WHEN wrapping THEN it is preserved; null means there is no next page.</summary>
    [Fact]
    public void CursorPage_ShouldRetainOpaqueCursorAndEmptyTerminalPage()
    {
        string[] rows = ["row"];
        const string token = " a+/= ";
        var page = new CursorPageResponse<string>(rows, size: 4, nextCursor: token);
        var end = new CursorPageResponse<string>([], size: 4);

        ReferenceEquals(page.Items, rows).Should().BeTrue();
        page.Size.Should().Be(4);
        page.NextCursor.Should().Be(token);
        end.Items.Should().BeEmpty();
        end.NextCursor.Should().BeNull();
    }

    /// <summary>GIVEN an invalid offset page number or size WHEN constructed THEN the invalid argument is rejected.</summary>
    [Theory]
    [InlineData(0, 1, "page")]
    [InlineData(-1, 1, "page")]
    [InlineData(1, 0, "size")]
    [InlineData(1, -1, "size")]
    public void Page_ShouldRejectNonPositivePageAndSize(int page, int size, string parameter)
    {
        Action create = () => _ = new PagedResponse<int>([], page, size);

        create.Should().Throw<ArgumentOutOfRangeException>().WithParameterName(parameter);
    }

    /// <summary>GIVEN a negative total or null list WHEN constructed THEN the invalid argument is rejected.</summary>
    [Fact]
    public void Page_ShouldRejectNegativeTotalAndNullItems()
    {
        Action negative = () => _ = new PagedResponse<int>([], 1, 1, -1);
        Action missing = () => _ = new PagedResponse<int>(null!, 1, 1);

        negative.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("total");
        missing.Should().Throw<ArgumentNullException>().WithParameterName("items");
    }

    /// <summary>GIVEN invalid cursor page size WHEN constructed THEN the invalid argument is rejected.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CursorPage_ShouldRejectNonPositiveSize(int size)
    {
        Action create = () => _ = new CursorPageResponse<int>([], size);

        create.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("size");
    }

    /// <summary>GIVEN null items or a blank continuation token WHEN constructed THEN the invalid argument is rejected.</summary>
    [Fact]
    public void CursorPage_ShouldRejectMissingItemsAndBlankCursor()
    {
        Action missing = () => _ = new CursorPageResponse<int>(null!, 1);
        Action blank = () => _ = new CursorPageResponse<int>([], 1, " ");
        Action empty = () => _ = new CursorPageResponse<int>([], 1, "");

        missing.Should().Throw<ArgumentNullException>().WithParameterName("items");
        blank.Should().Throw<ArgumentException>().WithParameterName("nextCursor");
        empty.Should().Throw<ArgumentException>().WithParameterName("nextCursor");
    }

    /// <summary>GIVEN a page as the success value WHEN mapped THEN existing MVC and Minimal API adapters preserve it and errors.</summary>
    [Fact]
    public void Page_ShouldUseExistingResultAdapters()
    {
        var page = new PagedResponse<int>([1], 1, 10, 1);
        var result = Result<PagedResponse<int>>.Success(page);

        var minimal = result.ToHttpResult();
        ((IStatusCodeHttpResult)minimal).StatusCode.Should().Be(200);
        ReferenceEquals(((IValueHttpResult)minimal).Value, page).Should().BeTrue();
        ReferenceEquals(result.ToActionResult().Value, page).Should().BeTrue();

        var failed = Result<PagedResponse<int>>.Failure(Error.NotFound("Missing"));
        ((IStatusCodeHttpResult)failed.ToHttpResult()).StatusCode.Should().Be(404);
        failed.ToActionResult().Result.Should().BeOfType<ObjectResult>()
            .Which.StatusCode.Should().Be(404);
    }

    /// <summary>GIVEN source-generated JSON metadata WHEN pages are serialized THEN metadata is explicit and round-trips.</summary>
    [Fact]
    public void Pagination_ShouldRoundTripWithSourceGeneratedJson()
    {
        var offsetType = PaginationJsonContext.Default.IntPage;
        var unknown = new PagedResponse<int>([1], 2, 4);
        var json = JsonSerializer.Serialize(unknown, offsetType);
        using var document = JsonDocument.Parse(json);
        document.RootElement.GetProperty("total").ValueKind.Should().Be(JsonValueKind.Null);
        document.RootElement.GetProperty("page").GetInt32().Should().Be(2);
        document.RootElement.GetProperty("size").GetInt32().Should().Be(4);
        document.RootElement.TryGetProperty("nextCursor", out _).Should().BeFalse();
        var copy = JsonSerializer.Deserialize(json, offsetType)!;
        copy.Items.Should().Equal(1);
        copy.Total.Should().BeNull();

        var known = new PagedResponse<int>([], 1, 4, 0);
        JsonSerializer.Deserialize(JsonSerializer.Serialize(known, offsetType), offsetType)!
            .Total.Should().Be(0);

        var cursorType = PaginationJsonContext.Default.IntCursorPage;
        var cursor = new CursorPageResponse<int>([2], 4, "next");
        var cursorJson = JsonSerializer.Serialize(cursor, cursorType);
        using var cursorDocument = JsonDocument.Parse(cursorJson);
        cursorDocument.RootElement.GetProperty("nextCursor").GetString().Should().Be("next");
        cursorDocument.RootElement.TryGetProperty("page", out _).Should().BeFalse();
        var cursorCopy = JsonSerializer.Deserialize(cursorJson, cursorType)!;
        cursorCopy.Items.Should().Equal(2);
        cursorCopy.NextCursor.Should().Be("next");
        var last = new CursorPageResponse<int>([], 4);
        JsonSerializer.Deserialize(JsonSerializer.Serialize(last, cursorType), cursorType)!
            .NextCursor.Should().BeNull();
    }

    private sealed class UnreadableList : IReadOnlyList<int>
    {
        public int Count => throw new InvalidOperationException("Count accessed.");
        public int this[int index] => throw new InvalidOperationException("Index accessed.");
        public IEnumerator<int> GetEnumerator() => throw new InvalidOperationException("Enumerated.");
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(PagedResponse<int>), TypeInfoPropertyName = "IntPage")]
[JsonSerializable(typeof(CursorPageResponse<int>), TypeInfoPropertyName = "IntCursorPage")]
internal partial class PaginationJsonContext : JsonSerializerContext { }
