// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using ResulTus;
using ResulTus.AspNetCore;

var endpoint = Result<string>.Failure(Error.NotFound("Missing")).ToHttpResult();
if (endpoint is not IStatusCodeHttpResult { StatusCode: 404 })
    throw new InvalidOperationException("HTTP result mapping failed.");

var page = new PagedResponse<int>([1, 2], page: 1, size: 2);
var success = Result<PagedResponse<int>>.Success(page).ToHttpResult();
if (success is not IStatusCodeHttpResult { StatusCode: 200 }
    || success is not IValueHttpResult value || !ReferenceEquals(value.Value, page))
    throw new InvalidOperationException("Pagination HTTP success mapping failed.");

var json = JsonSerializer.Serialize(page, PaginationConsumerJsonContext.Default.IntPage);
var roundtrip = JsonSerializer.Deserialize(json, PaginationConsumerJsonContext.Default.IntPage);
if (roundtrip is null || roundtrip.Items.Count != 2 || roundtrip.Total is not null)
    throw new InvalidOperationException("Pagination metadata roundtrip failed.");

var cursor = new CursorPageResponse<int>([], size: 4, nextCursor: "next");
var cursorJson = JsonSerializer.Serialize(cursor, PaginationConsumerJsonContext.Default.IntCursorPage);
var cursorRoundtrip = JsonSerializer.Deserialize(cursorJson, PaginationConsumerJsonContext.Default.IntCursorPage);
if (cursorRoundtrip is null || cursorRoundtrip.NextCursor != "next" || cursorRoundtrip.Items.Count != 0)
    throw new InvalidOperationException("Cursor pagination metadata roundtrip failed.");

[JsonSerializable(typeof(PagedResponse<int>), TypeInfoPropertyName = "IntPage")]
[JsonSerializable(typeof(CursorPageResponse<int>), TypeInfoPropertyName = "IntCursorPage")]
internal partial class PaginationConsumerJsonContext : JsonSerializerContext { }
