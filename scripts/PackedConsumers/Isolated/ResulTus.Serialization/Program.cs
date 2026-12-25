// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;
using ResulTus;
using ResulTus.Serialization;

var options = new JsonSerializerOptions().AddResulTusConverters();
var json = JsonSerializer.Serialize(Result<int>.Success(42), options);
if (!JsonSerializer.Deserialize<Result<int>>(json, options).TryGetValue(out var value) || value != 42)
    throw new InvalidOperationException("Serialization round-trip failed.");
