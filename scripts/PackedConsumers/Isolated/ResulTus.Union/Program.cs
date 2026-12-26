// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;
using ResulTus.Union;
using ResulTus.Union.Serialization;

if (Option<int>.Some(42).Match(value => value, () => 0) != 42)
    throw new InvalidOperationException("Option matching failed.");

var strict = new JsonSerializerOptions().AddResulTusUnionConverters(UnionJsonReadOptions.Strict);
if (JsonSerializer.Deserialize<Option<int>>("""{"isSome":true,"value":42}""", strict) != Option<int>.Some(42))
    throw new InvalidOperationException("Strict Union JSON failed.");
try
{
    JsonSerializer.Deserialize<Option<int>>("""{"isSome":false,"value":42}""", strict);
    throw new InvalidOperationException("Strict Union JSON accepted a contradiction.");
}
catch (JsonException)
{
}
