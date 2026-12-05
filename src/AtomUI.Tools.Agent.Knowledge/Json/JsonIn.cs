#if NET
using System.Text.Json;

namespace AtomUI.Tools.Agent.Knowledge;

internal static class JsonIn
{
    public static int ReadVersion(JsonElement root, string document)
    {
        var version = Int(root, "schemaVersion");
        if (version != 1)
        {
            throw new InvalidOperationException($"Unsupported agent {document} schemaVersion '{version}'.");
        }

        return version;
    }

    public static List<T> Items<T>(JsonElement element, string name, Func<JsonElement, T> read)
    {
        var list = new List<T>();
        if (element.TryGetProperty(name, out var array))
        {
            foreach (var item in array.EnumerateArray())
            {
                list.Add(read(item));
            }
        }

        return list;
    }

    public static List<string> Strings(JsonElement element, string name) => Items(element, name, x => x.GetString() ?? "");

    public static string Req(JsonElement element, string name) => Opt(element, name) ?? "";

    public static string? Opt(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) ? value.GetString() : null;

    public static bool Bool(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.GetBoolean();

    public static int Int(JsonElement element, string name, int fallback = 0)
        => OptInt(element, name) ?? fallback;

    public static int? OptInt(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;

    public static LocalizedText? Text(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        var result = new LocalizedText();
        foreach (var translation in value.EnumerateObject())
        {
            result.Set(translation.Name, translation.Value.GetString() ?? "");
        }

        return result;
    }
}
#endif
