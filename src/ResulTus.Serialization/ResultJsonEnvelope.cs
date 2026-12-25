// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;

namespace ResulTus.Serialization;

/// <summary>Validates a strict Result envelope before invoking any payload converter.</summary>
internal static class ResultJsonEnvelope
{
    // Utf8JsonReader is copied by value; the actual converter retains the original reader.
    // The strict path makes a second streaming pass without buffering the envelope or payload.
    internal static void Validate(Utf8JsonReader reader, bool allowsValue)
    {
        bool? isSuccess = null;
        var hasValue = false;
        var hasError = false;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                if (isSuccess is null)
                {
                    throw new JsonException("The Result object is missing the required 'isSuccess' property.");
                }

                if (isSuccess.Value ? hasError || (allowsValue && !hasValue) : hasValue || !hasError)
                {
                    throw new JsonException("The Result object carries missing or contradictory payload fields.");
                }

                return;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected a Result property.");
            }

            if (reader.ValueTextEquals("isSuccess"))
            {
                if (isSuccess.HasValue)
                {
                    throw new JsonException("Duplicate Result property 'isSuccess'.");
                }

                reader.Read();
                isSuccess = UnitResultJsonConverter.ReadBoolean(ref reader, "isSuccess");
            }
            else if (reader.ValueTextEquals("value") && allowsValue)
            {
                if (hasValue)
                {
                    throw new JsonException("Duplicate Result property 'value'.");
                }

                hasValue = true;
                reader.Read();
                reader.Skip();
            }
            else if (reader.ValueTextEquals("error"))
            {
                if (hasError)
                {
                    throw new JsonException("Duplicate Result property 'error'.");
                }

                hasError = true;
                reader.Read();
                reader.Skip();
            }
            else
            {
                throw new JsonException("Unknown Result envelope property.");
            }
        }

        throw new JsonException("Unexpected end of JSON while reading a Result.");
    }
}
