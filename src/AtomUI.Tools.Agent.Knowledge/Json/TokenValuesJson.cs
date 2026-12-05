#if NET
using System.Text.Json;
using static AtomUI.Tools.Agent.Knowledge.JsonIn;
#endif

namespace AtomUI.Tools.Agent.Knowledge;

/// <summary>Reads and writes the standalone Token snapshot.</summary>
public static class TokenValuesJson
{
    public static string Write(TokenValuesDocument document)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        var variantOrder = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var variant in document.Variants)
        {
            if (!variantOrder.ContainsKey(variant.Id))
            {
                variantOrder.Add(variant.Id, variantOrder.Count);
            }
        }

        var writer = new JsonOut(indented: true);
        writer.BeginObject();
        writer.Int("contractVersion", document.ContractVersion);
        writer.Objects("variants", document.Variants, WriteVariant);
        WriteTokenMap(writer, "globalTokens", document.GlobalTokens, variantOrder);
        writer.Name("controlTokens");
        writer.BeginObject();
        foreach (var tokenSet in document.ControlTokens.OrderBy(set => set.TokenSet, StringComparer.Ordinal))
        {
            WriteTokenMap(writer, tokenSet.TokenSet, tokenSet.Tokens, variantOrder);
        }

        writer.EndObject();
        writer.EndObject();
        writer.Raw("\n");
        return writer.ToString();
    }

    internal static void WriteVariant(JsonOut o, TokenVariantKnowledge variant)
    {
        o.Str("id", variant.Id);
        o.Name("dimensions");
        o.BeginObject();
        foreach (var dimension in variant.Dimensions)
        {
            o.Str(dimension.Key, dimension.Value);
        }

        o.EndObject();
        o.Bool("featured", variant.Featured);
    }

    internal static void WriteValues(JsonOut o, string name, List<TokenVariantValueKnowledge> values)
    {
        if (values.Count > 0)
        {
            WriteVariantMap(o, name, values);
        }
    }

    internal static void WriteTokenMap(
        JsonOut o, string name, List<TokenValueSetKnowledge> tokens, IReadOnlyDictionary<string, int>? variantOrder = null)
    {
        o.Name(name);
        o.BeginObject();
        foreach (var token in tokens.OrderBy(t => t.Token, StringComparer.Ordinal))
        {
            var values = variantOrder is null
                ? (IEnumerable<TokenVariantValueKnowledge>)token.Values
                : token.Values.OrderBy(v => variantOrder.TryGetValue(v.Variant, out var index) ? index : int.MaxValue);
            WriteVariantMap(o, token.Token, values);
        }

        o.EndObject();
    }

    private static void WriteVariantMap(JsonOut o, string name, IEnumerable<TokenVariantValueKnowledge> values)
    {
        o.Name(name);
        o.BeginObject();
        foreach (var value in values)
        {
            o.Str(value.Variant, value.Value);
        }

        o.EndObject();
    }

#if NET
    public static TokenValuesDocument Read(string json)
    {
        using var parsed = JsonDocument.Parse(json);
        var root = parsed.RootElement;
        var document = new TokenValuesDocument
        {
            ContractVersion = Int(root, "contractVersion"),
            Variants = Items(root, "variants", ReadVariant),
            GlobalTokens = ReadTokenMap(root, "globalTokens"),
        };
        if (root.TryGetProperty("controlTokens", out var sets))
        {
            foreach (var set in sets.EnumerateObject())
            {
                document.ControlTokens.Add(new ControlTokenValuesKnowledge { TokenSet = set.Name, Tokens = ReadTokenMap(set.Value) });
            }
        }

        return document;
    }

    internal static TokenVariantKnowledge ReadVariant(JsonElement e)
    {
        var variant = new TokenVariantKnowledge { Id = Req(e, "id"), Featured = Bool(e, "featured") };
        if (e.TryGetProperty("dimensions", out var dimensions))
        {
            foreach (var dimension in dimensions.EnumerateObject())
            {
                variant.Dimensions.Add(new KeyValuePair<string, string>(dimension.Name, dimension.Value.GetString() ?? ""));
            }
        }

        return variant;
    }

    internal static List<TokenVariantValueKnowledge> ReadValues(JsonElement e, string name)
        => e.TryGetProperty(name, out var map) ? ReadVariantMap(map) : [];

    internal static List<TokenValueSetKnowledge> ReadTokenMap(JsonElement e, string name)
        => e.TryGetProperty(name, out var map) ? ReadTokenMap(map) : [];

    private static List<TokenValueSetKnowledge> ReadTokenMap(JsonElement map)
        => map.EnumerateObject().Select(token => new TokenValueSetKnowledge
        {
            Token = token.Name,
            Values = ReadVariantMap(token.Value),
        }).ToList();

    private static List<TokenVariantValueKnowledge> ReadVariantMap(JsonElement map)
        => map.EnumerateObject().Select(value => new TokenVariantValueKnowledge
        {
            Variant = value.Name,
            Value = value.Value.GetString() ?? "",
        }).ToList();
#endif
}
