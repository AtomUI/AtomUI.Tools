#if NET
using System.Text.Json;

namespace AtomUI.Tools.Agent.Knowledge;

/// <summary>
/// Reads a knowledge manifest back into the model. Restores every field <see cref="KnowledgeJsonWriter"/> emits.
/// </summary>
public static class KnowledgeJsonReader
{
    public static KnowledgeDocument Read(string json)
    {
        using var parsed = JsonDocument.Parse(json);
        var root = parsed.RootElement;
        var version = root.TryGetProperty("schemaVersion", out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : 0;
        if (version != 1)
        {
            throw new InvalidOperationException($"Unsupported agent knowledge schemaVersion '{version}'.");
        }

        var doc = new KnowledgeDocument { SchemaVersion = version };
        if (root.TryGetProperty("assembly", out var assembly))
        {
            doc.Assembly = new AssemblyKnowledge { Name = Req(assembly, "name"), PackageId = Opt(assembly, "packageId"), Version = Opt(assembly, "version") };
        }

        if (root.TryGetProperty("extractor", out var extractor))
        {
            doc.Extractor = new ExtractorKnowledge { Name = Req(extractor, "name"), Version = Req(extractor, "version") };
        }

        doc.Dependencies = Items(root, "dependencies", e => new DependencyKnowledge { PackageId = Req(e, "packageId"), Version = Req(e, "version") });
        doc.Xmlns = Items(root, "xmlns", e => new XmlnsKnowledge { Uri = Req(e, "uri"), Prefix = Opt(e, "prefix"), ClrNamespaces = Strings(e, "clrNamespaces") });
        doc.Components = Items(root, "components", ReadComponent);
        doc.DataTypes = Items(root, "dataTypes", ReadDataType);
        doc.Enums = Items(root, "enums", e => new EnumKnowledge
        {
            Id = Req(e, "id"),
            Name = Req(e, "name"),
            Namespace = Req(e, "namespace"),
            Flags = Bool(e, "flags"),
            Summary = Opt(e, "summary"),
            Members = Items(e, "members", m => new EnumMemberKnowledge
            {
                Id = Req(m, "id"),
                Name = Req(m, "name"),
                Value = m.TryGetProperty("value", out var value) ? value.GetInt64() : 0,
                Summary = Opt(m, "summary"),
            }),
        });
        doc.GlobalTokens = Items(root, "globalTokens", e => new GlobalTokenKnowledge
        {
            Name = Req(e, "name"),
            Layer = Req(e, "layer"),
            Type = Req(e, "type"),
            Summary = Opt(e, "summary"),
            Expression = Opt(e, "expression"),
            Values = Values(e),
        });
        doc.TokenAlgorithms = Strings(root, "tokenAlgorithms");
        return doc;
    }

    private static ComponentKnowledge ReadComponent(JsonElement e)
    {
        var c = new ComponentKnowledge
        {
            Id = Req(e, "id"),
            Name = Req(e, "name"),
            Kind = Req(e, "kind"),
            Category = Req(e, "category"),
            Group = Opt(e, "group"),
            Namespace = Req(e, "namespace"),
            Summary = Opt(e, "summary"),
            BaseTypes = Strings(e, "baseTypes"),
            NameConflicts = Strings(e, "nameConflicts"),
            ContentProperty = Opt(e, "contentProperty"),
            Properties = Items(e, "properties", ReadProperty),
            Events = Items(e, "events", x => new EventKnowledge
            {
                Id = Req(x, "id"),
                Name = Req(x, "name"),
                Kind = Req(x, "kind"),
                ArgsType = Req(x, "argsType"),
                Cancelable = Bool(x, "cancelable"),
                DeclaredBy = Req(x, "declaredBy"),
                Summary = Opt(x, "summary"),
            }),
            Methods = Items(e, "methods", x => new MethodKnowledge
            {
                Id = Req(x, "id"),
                Name = Req(x, "name"),
                Static = Bool(x, "static"),
                Signature = Req(x, "signature"),
                DeclaredBy = Req(x, "declaredBy"),
                Summary = Opt(x, "summary"),
            }),
            ItemData = Items(e, "itemData", x => new ItemDataKnowledge
            {
                ItemsProperty = Req(x, "itemsProperty"),
                DataType = Req(x, "dataType"),
                Implementations = Strings(x, "implementations"),
            }),
            PseudoClasses = Items(e, "pseudoClasses", x => new PseudoClassKnowledge { Name = Req(x, "name"), Summary = Opt(x, "summary") }),
            SemanticParts = Items(e, "semanticParts", x => new SemanticPartKnowledge
            {
                Name = Req(x, "name"),
                SelectorClass = Req(x, "selectorClass"),
                StyleType = Opt(x, "styleType"),
                ContractType = Opt(x, "contractType"),
                Cardinality = Opt(x, "cardinality"),
                Customization = Opt(x, "customization"),
                CrossVisualRoot = Bool(x, "crossVisualRoot"),
                RuntimeCreated = Bool(x, "runtimeCreated"),
                Since = Opt(x, "since"),
            }),
            TemplateParts = Items(e, "templateParts", x => new TemplatePartKnowledge { Name = Req(x, "name"), Type = Req(x, "type"), Stability = Req(x, "stability") }),
            Obsolete = ReadObsolete(e),
        };
        if (e.TryGetProperty("controlTokens", out var tokens))
        {
            c.ControlTokens = new ControlTokensKnowledge
            {
                Identity = Req(tokens, "identity"),
                KindType = Req(tokens, "kindType"),
                Tokens = Items(tokens, "tokens", x => new TokenKnowledge
                {
                    Name = Req(x, "name"),
                    Type = Req(x, "type"),
                    Summary = Opt(x, "summary"),
                    Expression = Opt(x, "expression"),
                    Values = Values(x),
                }),
            };
        }

        return c;
    }

    private static PropertyKnowledge ReadProperty(JsonElement e) => new PropertyKnowledge
    {
        Id = Req(e, "id"),
        Name = Req(e, "name"),
        Kind = Req(e, "kind"),
        Type = Req(e, "type"),
        DeclaredBy = Req(e, "declaredBy"),
        Access = Req(e, "access"),
        BindingMode = Opt(e, "bindingMode"),
        Inherits = Bool(e, "inherits"),
        Defaults = Items(e, "defaults", x => new DefaultValueKnowledge
        {
            Source = Req(x, "source"),
            Value = Opt(x, "value"),
            Condition = Opt(x, "condition"),
            TokenRef = Opt(x, "tokenRef"),
        }),
        TemplateOf = Opt(e, "templateOf"),
        DependsOn = Strings(e, "dependsOn"),
        Summary = Opt(e, "summary"),
        Since = Opt(e, "since"),
        Obsolete = ReadObsolete(e),
    };

    private static DataTypeKnowledge ReadDataType(JsonElement e) => new DataTypeKnowledge
    {
        Id = Req(e, "id"),
        Name = Req(e, "name"),
        Kind = Req(e, "kind"),
        Namespace = Req(e, "namespace"),
        Summary = Opt(e, "summary"),
        Properties = Items(e, "properties", ReadProperty),
        Implements = Strings(e, "implements"),
    };

    private static ObsoleteKnowledge? ReadObsolete(JsonElement e)
        => e.TryGetProperty("obsolete", out var o) ? new ObsoleteKnowledge { Message = Req(o, "message"), Replacement = Opt(o, "replacement") } : null;

    private static List<TokenValueKnowledge> Values(JsonElement e)
    {
        var list = new List<TokenValueKnowledge>();
        if (e.TryGetProperty("values", out var values))
        {
            foreach (var p in values.EnumerateObject())
            {
                list.Add(new TokenValueKnowledge { Algorithm = p.Name, Value = p.Value.GetString() ?? "" });
            }
        }

        return list;
    }

    private static List<T> Items<T>(JsonElement e, string name, Func<JsonElement, T> read)
    {
        var list = new List<T>();
        if (e.TryGetProperty(name, out var array))
        {
            foreach (var item in array.EnumerateArray())
            {
                list.Add(read(item));
            }
        }

        return list;
    }

    private static List<string> Strings(JsonElement e, string name) => Items(e, name, x => x.GetString() ?? "");

    private static string Req(JsonElement e, string name) => e.TryGetProperty(name, out var v) ? v.GetString() ?? "" : "";

    private static string? Opt(JsonElement e, string name) => e.TryGetProperty(name, out var v) ? v.GetString() : null;

    private static bool Bool(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.GetBoolean();
}
#endif
