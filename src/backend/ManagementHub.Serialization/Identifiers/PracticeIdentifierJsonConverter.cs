using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using ManagementHub.Models.Domain.Practices;

namespace ManagementHub.Serialization.Identifiers;

public sealed class PracticeIdentifierJsonConverter : JsonConverter<PracticeIdentifier>
{
	public override PracticeIdentifier Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		if (reader.TokenType != JsonTokenType.String ||
			!PracticeIdentifier.TryParse(reader.GetString()!, out var identifier))
		{
			throw new JsonException($"Could not read a {nameof(PracticeIdentifier)}.");
		}

		return identifier;
	}

	public override void Write(Utf8JsonWriter writer, PracticeIdentifier value, JsonSerializerOptions options) =>
		writer.WriteStringValue(value.ToString());
}
