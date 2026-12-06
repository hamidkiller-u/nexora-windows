using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nexora.Core.Configuration;

public sealed class AppLanguageConverter : JsonConverter<AppLanguage>
{
	public override AppLanguage Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		switch (reader.TokenType)
		{
		case JsonTokenType.Number:
			if (!Enum.IsDefined(typeof(AppLanguage), reader.GetInt32()))
			{
				return AppLanguage.NotSet;
			}
			return (AppLanguage)reader.GetInt32();
		case JsonTokenType.String:
		{
			string text = reader.GetString();
			switch (text?.ToLowerInvariant())
			{
			case "fa":
			case "fa-ir":
			case "persian":
				return AppLanguage.Persian;
			case "en":
			case "en-us":
			case "english":
				return AppLanguage.English;
			default:
			{
				AppLanguage result;
				return Enum.TryParse<AppLanguage>(text, ignoreCase: true, out result) ? result : AppLanguage.NotSet;
			}
			}
		}
		default:
			return AppLanguage.NotSet;
		}
	}

	public override void Write(Utf8JsonWriter writer, AppLanguage value, JsonSerializerOptions options)
	{
		ArgumentNullException.ThrowIfNull(writer, "writer");
		writer.WriteNumberValue((int)value);
	}
}
