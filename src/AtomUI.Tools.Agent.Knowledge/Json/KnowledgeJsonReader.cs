#if NET
using System.Text.Json;
using static AtomUI.Tools.Agent.Knowledge.JsonIn;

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
        var doc = new KnowledgeDocument
        {
            SchemaVersion = ReadVersion(root, "knowledge"),
            Standard = Int(root, "standard", fallback: 1),
            ExtensionDescriptors = ExtensionJson.ReadDescriptors(root),
        };
        if (root.TryGetProperty("assembly", out var assembly))
        {
            doc.Assembly = new AssemblyKnowledge { Name = Req(assembly, "name"), PackageId = Opt(assembly, "packageId"), Version = Opt(assembly, "version") };
        }

        if (root.TryGetProperty("extractor", out var extractor))
        {
            doc.Extractor = ReadExtractor(extractor);
        }

        doc.Dependencies = Items(root, "dependencies", e => new DependencyKnowledge { PackageId = Req(e, "packageId"), Version = Req(e, "version") });
        doc.Xmlns = Items(root, "xmlns", ReadXmlns);
        doc.Components = Items(root, "components", e => ReadComponent(e, doc.ExtensionDescriptors, bundle: false));
        doc.DataTypes = Items(root, "dataTypes", e => ReadDataType(e, bundle: false));
        doc.Enums = Items(root, "enums", e => ReadEnum(e, bundle: false));
        doc.GlobalTokens = Items(root, "globalTokens", e => ReadGlobalToken(e, bundle: false));
        doc.StandaloneControlTokens = Items(root, "standaloneControlTokens", e => ReadControlTokens(e, bundle: false));
        doc.Extensions = ExtensionJson.ReadEntries(root, "extensions", doc.ExtensionDescriptors);
        return doc;
    }

    internal static ExtractorKnowledge ReadExtractor(JsonElement e)
        => new() { Name = Req(e, "name"), Version = Req(e, "version") };

    internal static XmlnsKnowledge ReadXmlns(JsonElement e)
        => new() { Uri = Req(e, "uri"), Prefix = Opt(e, "prefix"), ClrNamespaces = Strings(e, "clrNamespaces") };

    internal static EnumKnowledge ReadEnum(JsonElement e, bool bundle) => new()
    {
        Id = Req(e, "id"),
        Assembly = BundleString(e, "assembly", bundle),
        Name = Req(e, "name"),
        Namespace = Req(e, "namespace"),
        Flags = Bool(e, "flags"),
        Summary = ReadSummary(e, bundle),
        LocalizedSummary = BundleSummary(e, bundle),
        Since = BundleString(e, "since", bundle),
        Members = Items(e, "members", m => new EnumMemberKnowledge
        {
            Id = Req(m, "id"),
            Name = Req(m, "name"),
            Value = m.TryGetProperty("value", out var value) ? value.GetInt64() : 0,
            Summary = ReadSummary(m, bundle),
            LocalizedSummary = BundleSummary(m, bundle),
            Since = BundleString(m, "since", bundle),
        }),
    };

    internal static GlobalTokenKnowledge ReadGlobalToken(JsonElement e, bool bundle) => new()
    {
        Name = Req(e, "name"),
        Assembly = BundleString(e, "assembly", bundle),
        Layer = Req(e, "layer"),
        Type = Req(e, "type"),
        Summary = ReadSummary(e, bundle),
        LocalizedSummary = BundleSummary(e, bundle),
        Since = BundleString(e, "since", bundle),
        Values = bundle ? TokenValuesJson.ReadValues(e, "values") : [],
    };

    internal static ComponentKnowledge ReadComponent(JsonElement e, IReadOnlyList<ExtensionDescriptorKnowledge> descriptors, bool bundle)
    {
        var c = new ComponentKnowledge
        {
            Id = Req(e, "id"),
            Assembly = BundleString(e, "assembly", bundle),
            Name = Req(e, "name"),
            Kind = Req(e, "kind"),
            Category = Req(e, "category"),
            Group = Opt(e, "group"),
            Namespace = Req(e, "namespace"),
            Summary = ReadSummary(e, bundle),
            LocalizedSummary = BundleSummary(e, bundle),
            Since = BundleString(e, "since", bundle),
            BaseTypes = Strings(e, "baseTypes"),
            NameConflicts = Strings(e, "nameConflicts"),
            ContentProperty = Opt(e, "contentProperty"),
            Properties = Items(e, "properties", x => ReadProperty(x, bundle)),
            Events = Items(e, "events", x => new EventKnowledge
            {
                Id = Req(x, "id"),
                Name = Req(x, "name"),
                Kind = Req(x, "kind"),
                ArgsType = Req(x, "argsType"),
                Cancelable = Bool(x, "cancelable"),
                DeclaredBy = Req(x, "declaredBy"),
                Summary = ReadSummary(x, bundle),
                LocalizedSummary = BundleSummary(x, bundle),
                Since = BundleString(x, "since", bundle),
            }),
            Methods = Items(e, "methods", x => new MethodKnowledge
            {
                Id = Req(x, "id"),
                Name = Req(x, "name"),
                Static = Bool(x, "static"),
                Signature = Req(x, "signature"),
                DeclaredBy = Req(x, "declaredBy"),
                Summary = ReadSummary(x, bundle),
                LocalizedSummary = BundleSummary(x, bundle),
                Since = BundleString(x, "since", bundle),
            }),
            ItemData = Items(e, "itemData", x => new ItemDataKnowledge
            {
                ItemsProperty = Req(x, "itemsProperty"),
                DataType = Req(x, "dataType"),
                Implementations = Strings(x, "implementations"),
            }),
            PseudoClasses = Items(e, "pseudoClasses", x => new PseudoClassKnowledge
            {
                Name = Req(x, "name"),
                Summary = ReadSummary(x, bundle),
                LocalizedSummary = BundleSummary(x, bundle),
            }),
            SemanticParts = Items(e, "semanticParts", x => new SemanticPartKnowledge
            {
                Name = Req(x, "name"),
                SelectorClass = Opt(x, "selectorClass"),
                StyleType = Opt(x, "styleType"),
                ContractType = Opt(x, "contractType"),
                Cardinality = Opt(x, "cardinality"),
                Customization = Opt(x, "customization"),
                CrossVisualRoot = Bool(x, "crossVisualRoot"),
                RuntimeCreated = Bool(x, "runtimeCreated"),
                Since = Opt(x, "since"),
                LocalizedSummary = BundleSummary(x, bundle),
            }),
            TemplateParts = Items(e, "templateParts", x => new TemplatePartKnowledge { Name = Req(x, "name"), Type = Req(x, "type"), Stability = Req(x, "stability") }),
            Obsolete = ReadObsolete(e),
            Extensions = ExtensionJson.ReadEntries(e, "extensions", descriptors),
        };
        if (e.TryGetProperty("abstractTemplate", out var template))
        {
            c.AbstractTemplate = new AbstractTemplateKnowledge
            {
                Theme = Req(template, "theme"),
                Root = ReadTemplateNode(template.GetProperty("root")),
            };
        }

        if (bundle)
        {
            BundleJsonReader.ReadNarrative(e, c);
        }

        if (e.TryGetProperty("controlTokens", out var tokens))
        {
            c.ControlTokens = ReadControlTokens(tokens, bundle);
        }

        return c;
    }

    internal static ControlTokensKnowledge ReadControlTokens(JsonElement e, bool bundle) => new()
    {
        Id = Req(e, "id"),
        Assembly = BundleString(e, "assembly", bundle),
        Identity = Opt(e, "identity"),
        KindType = Opt(e, "kindType"),
        Tokens = Items(e, "tokens", token => new TokenKnowledge
        {
            Name = Req(token, "name"),
            Type = Req(token, "type"),
            Summary = ReadSummary(token, bundle),
            LocalizedSummary = BundleSummary(token, bundle),
            Since = BundleString(token, "since", bundle),
            Values = bundle ? TokenValuesJson.ReadValues(token, "values") : [],
        }),
    };

    private static TemplateNodeKnowledge ReadTemplateNode(JsonElement e) => new()
    {
        Type = Req(e, "type"),
        Name = Opt(e, "name"),
        Stability = Opt(e, "stability"),
        Truncated = Bool(e, "truncated"),
        Children = Items(e, "children", ReadTemplateNode),
    };

    private static PropertyKnowledge ReadProperty(JsonElement e, bool bundle) => new PropertyKnowledge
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
        AttachedTargetType = Opt(e, "attachedTargetType"),
        TemplateOf = Opt(e, "templateOf"),
        DependsOn = Strings(e, "dependsOn"),
        Summary = ReadSummary(e, bundle),
        LocalizedSummary = BundleSummary(e, bundle),
        Since = Opt(e, "since"),
        Obsolete = ReadObsolete(e),
    };

    internal static DataTypeKnowledge ReadDataType(JsonElement e, bool bundle) => new DataTypeKnowledge
    {
        Id = Req(e, "id"),
        Name = Req(e, "name"),
        Kind = Req(e, "kind"),
        Namespace = Req(e, "namespace"),
        Assembly = BundleString(e, "assembly", bundle),
        Summary = ReadSummary(e, bundle),
        LocalizedSummary = BundleSummary(e, bundle),
        Since = BundleString(e, "since", bundle),
        Properties = Items(e, "properties", x => ReadProperty(x, bundle)),
        Implements = Strings(e, "implements"),
    };

    private static ObsoleteKnowledge? ReadObsolete(JsonElement e)
        => e.TryGetProperty("obsolete", out var o) ? new ObsoleteKnowledge { Message = Req(o, "message"), Replacement = Opt(o, "replacement") } : null;

    private static string? BundleString(JsonElement e, string name, bool bundle) => bundle ? Opt(e, name) : null;

    private static LocalizedText? BundleSummary(JsonElement e, bool bundle) => bundle ? Text(e, "summary") : null;

    private static string? ReadSummary(JsonElement e, bool bundle)
    {
        if (!bundle)
        {
            return Opt(e, "summary");
        }

        return e.TryGetProperty("summary", out var text) ? Opt(text, "en") : null;
    }
}
#endif
