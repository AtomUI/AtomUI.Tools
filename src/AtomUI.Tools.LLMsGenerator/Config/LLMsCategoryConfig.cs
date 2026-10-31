using System.Text.Json;
using System.Text.Json.Serialization;

namespace AtomUI.Tools.LLMsGenerator.Config;

[JsonConverter(typeof(LLMsCategoryConfigConverter))]
public sealed class LLMsCategoryConfig
{
    public string Id { get; set; } = string.Empty;

    public Dictionary<string, string> Titles { get; set; } = new(StringComparer.Ordinal);
}

public sealed class LLMsCategoryConfigConverter : JsonConverter<LLMsCategoryConfig>
{
    private const string ShapeMessage = "categories entries must be [id, {language: title}] pairs.";

    public override LLMsCategoryConfig Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException(ShapeMessage);
        }

        if (!reader.Read() || reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException(ShapeMessage);
        }

        var id = reader.GetString();
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new JsonException(ShapeMessage);
        }

        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException(ShapeMessage);
        }

        var titles = new Dictionary<string, string>(StringComparer.Ordinal);
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException(ShapeMessage);
            }

            var language = reader.GetString()!;
            if (!reader.Read() || reader.TokenType != JsonTokenType.String)
            {
                throw new JsonException(ShapeMessage);
            }

            titles[language] = reader.GetString()!;
        }

        if (reader.TokenType != JsonTokenType.EndObject || !reader.Read() || reader.TokenType != JsonTokenType.EndArray)
        {
            throw new JsonException(ShapeMessage);
        }

        return new LLMsCategoryConfig { Id = id, Titles = titles };
    }

    public override void Write(Utf8JsonWriter writer, LLMsCategoryConfig value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteStringValue(value.Id);
        writer.WriteStartObject();
        foreach (var (language, title) in value.Titles)
        {
            writer.WriteString(language, title);
        }

        writer.WriteEndObject();
        writer.WriteEndArray();
    }
}
