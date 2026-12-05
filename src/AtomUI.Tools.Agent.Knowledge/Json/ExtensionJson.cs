#if NET
using System.Text.Json;
using static AtomUI.Tools.Agent.Knowledge.JsonIn;
#endif

namespace AtomUI.Tools.Agent.Knowledge;

internal static class ExtensionJson
{
    public static void WriteDescriptors(JsonOut o, List<ExtensionDescriptorKnowledge> descriptors, bool omitEmptyFields = false)
    {
        o.OptObjects("extensionDescriptors", descriptors, (w, descriptor) =>
        {
            w.Str("namespace", descriptor.Namespace);
            w.Str("scope", descriptor.Scope);
            w.Text("titles", descriptor.Titles);
            if (!omitEmptyFields || descriptor.Fields.Count > 0)
            {
                w.Objects("fields", descriptor.Fields, (fieldWriter, field) =>
                {
                    fieldWriter.Str("name", field.Name);
                    fieldWriter.Str("type", field.Type);
                    fieldWriter.Text("titles", field.Titles);
                });
            }
        });
    }

    public static void WriteEntries(JsonOut o, string name, List<ExtensionEntryKnowledge> entries)
    {
        if (entries.Count == 0)
        {
            return;
        }

        o.Name(name);
        o.BeginObject();
        foreach (var entry in entries.OrderBy(e => e.Namespace, StringComparer.Ordinal))
        {
            o.Name(entry.Namespace);
            o.BeginObject();
            foreach (var field in entry.Fields)
            {
                WriteField(o, field);
            }

            o.EndObject();
        }

        o.EndObject();
    }

    private static void WriteField(JsonOut o, ExtensionFieldValueKnowledge field)
    {
        switch (field.Type)
        {
            case "string":
            case "id":
                o.Str(field.Name, field.Values.Single());
                break;
            case "number":
                o.Number(field.Name, field.Values.Single());
                break;
            case "boolean":
                var value = field.Values.Single();
                if (value != "true" && value != "false")
                {
                    throw new FormatException($"Invalid JSON boolean '{value}'.");
                }

                o.Bool(field.Name, value == "true");
                break;
            case "string[]":
            case "id[]":
                o.Strings(field.Name, field.Values);
                break;
            case "number[]":
                o.Name(field.Name);
                o.BeginArray();
                foreach (var number in field.Values)
                {
                    o.NumberValue(number);
                }

                o.EndArray();
                break;
            default:
                throw new FormatException($"Unsupported extension field type '{field.Type}'.");
        }
    }

#if NET
    public static List<ExtensionDescriptorKnowledge> ReadDescriptors(JsonElement root)
        => Items(root, "extensionDescriptors", descriptor => new ExtensionDescriptorKnowledge
        {
            Namespace = Req(descriptor, "namespace"),
            Scope = Req(descriptor, "scope"),
            Titles = Text(descriptor, "titles") ?? new(),
            Fields = Items(descriptor, "fields", field => new ExtensionFieldDescriptorKnowledge
            {
                Name = Req(field, "name"),
                Type = Req(field, "type"),
                Titles = Text(field, "titles") ?? new(),
            }),
        });

    public static List<ExtensionEntryKnowledge> ReadEntries(
        JsonElement root, string name, IReadOnlyList<ExtensionDescriptorKnowledge> descriptors)
    {
        var result = new List<ExtensionEntryKnowledge>();
        if (!root.TryGetProperty(name, out var extensions))
        {
            return result;
        }

        foreach (var extension in extensions.EnumerateObject())
        {
            var entry = new ExtensionEntryKnowledge { Namespace = extension.Name };
            var descriptor = descriptors.FirstOrDefault(d => d.Namespace == extension.Name);
            foreach (var field in extension.Value.EnumerateObject())
            {
                var type = descriptor?.Fields.FirstOrDefault(f => f.Name == field.Name)?.Type ?? InferType(field.Value);
                entry.Fields.Add(new ExtensionFieldValueKnowledge
                {
                    Name = field.Name,
                    Type = type,
                    Values = ReadValues(field.Value, type),
                });
            }

            result.Add(entry);
        }

        return result;
    }

    private static string InferType(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                return "string";
            case JsonValueKind.Number:
                return "number";
            case JsonValueKind.True:
            case JsonValueKind.False:
                return "boolean";
            case JsonValueKind.Array:
                var items = value.EnumerateArray();
                return items.MoveNext() && items.Current.ValueKind == JsonValueKind.Number ? "number[]" : "string[]";
            default:
                throw new JsonException($"Unsupported extension JSON kind '{value.ValueKind}'.");
        }
    }

    private static List<string> ReadValues(JsonElement value, string type) => type switch
    {
        "string" or "id" => [ReadText(value)],
        "number" => [ReadNumber(value)],
        "boolean" => [value.GetBoolean() ? "true" : "false"],
        "string[]" or "id[]" => value.EnumerateArray().Select(ReadText).ToList(),
        "number[]" => value.EnumerateArray().Select(ReadNumber).ToList(),
        _ => throw new JsonException($"Unsupported extension field type '{type}'."),
    };

    private static string ReadText(JsonElement value)
        => value.GetString() ?? throw new JsonException("An extension string cannot be null.");

    private static string ReadNumber(JsonElement value)
        => value.ValueKind == JsonValueKind.Number ? value.GetRawText() : throw new JsonException("Expected an extension number.");
#endif
}
