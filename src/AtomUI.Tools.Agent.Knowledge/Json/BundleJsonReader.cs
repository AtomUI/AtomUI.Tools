#if NET
using System.Text.Json;
using static AtomUI.Tools.Agent.Knowledge.JsonIn;

namespace AtomUI.Tools.Agent.Knowledge;

/// <summary>Reads a supported product knowledge bundle and ignores unknown optional properties.</summary>
public static class BundleJsonReader
{
    public static BundleDocument Read(string json)
    {
        using var parsed = JsonDocument.Parse(json);
        var root = parsed.RootElement;
        var version = ReadVersion(root, "bundle");
        var descriptors = ExtensionJson.ReadDescriptors(root);
        return new BundleDocument
        {
            SchemaVersion = version,
            Provenance = ReadProvenance(root.GetProperty("provenance")),
            Product = ReadProduct(root.GetProperty("product")),
            Assemblies = Items(root, "assemblies", e => new BundleAssembly
            {
                Name = Req(e, "name"),
                PackageId = Opt(e, "packageId"),
                Xmlns = Items(e, "xmlns", KnowledgeJsonReader.ReadXmlns),
            }),
            Dependencies = Items(root, "dependencies", e => new BundleDependency
            {
                PackageId = Req(e, "packageId"),
                Version = Req(e, "version"),
                Product = Opt(e, "product"),
                ProductVersion = Opt(e, "productVersion"),
            }),
            Components = Items(root, "components", e => KnowledgeJsonReader.ReadComponent(e, descriptors, bundle: true)),
            DataTypes = Items(root, "dataTypes", e => KnowledgeJsonReader.ReadDataType(e, bundle: true)),
            Enums = Items(root, "enums", e => KnowledgeJsonReader.ReadEnum(e, bundle: true)),
            GlobalTokens = Items(root, "globalTokens", e => KnowledgeJsonReader.ReadGlobalToken(e, bundle: true)),
            StandaloneControlTokens = Items(root, "standaloneControlTokens", e => KnowledgeJsonReader.ReadControlTokens(e, bundle: true)),
            TokenVariants = Items(root, "tokenVariants", TokenValuesJson.ReadVariant),
            ExternalTokenValues = Items(root, "externalTokenValues", e => new ExternalTokenValuesKnowledge
            {
                TokenSet = Req(e, "tokenSet"),
                Product = Req(e, "product"),
                ProductVersion = Req(e, "productVersion"),
                Url = Opt(e, "url"),
                Values = TokenValuesJson.ReadTokenMap(e, "values"),
            }),
            ExternalTypes = Items(root, "externalTypes", e => new ExternalTypeKnowledge
            {
                Id = Req(e, "id"),
                Product = Req(e, "product"),
                ProductVersion = Req(e, "productVersion"),
                Url = Opt(e, "url"),
            }),
            Guides = Items(root, "guides", e => new BundleGuide
            {
                Id = Req(e, "id"),
                Kind = Req(e, "kind"),
                Version = Opt(e, "version"),
                Source = Req(e, "source"),
                Content = Text(e, "content") ?? new(),
                Examples = Strings(e, "examples"),
                References = Strings(e, "references"),
            }),
            Rules = Items(root, "rules", e => new BundleRule
            {
                Id = Req(e, "id"),
                Level = Req(e, "level"),
                Statement = Text(e, "statement") ?? new(),
                BadExample = Opt(e, "badExample"),
                GoodExample = Opt(e, "goodExample"),
                References = Strings(e, "references"),
            }),
            Examples = Items(root, "examples", e => new BundleExample
            {
                Id = Req(e, "id"),
                Titles = Text(e, "titles") ?? new(),
                Files = Items(e, "files", file => new BundleExampleFile
                {
                    Path = Req(file, "path"),
                    Language = Req(file, "language"),
                    Content = Req(file, "content"),
                }),
            }),
            ExtensionDescriptors = descriptors,
            Extensions = ExtensionJson.ReadEntries(root, "extensions", descriptors),
        };
    }

    internal static void ReadNarrative(JsonElement e, ComponentKnowledge component)
    {
        component.NarrativeOf = Opt(e, "narrativeOf");
        if (e.TryGetProperty("narrative", out var n))
        {
            component.Narrative = new ComponentNarrativeKnowledge
            {
                Source = Req(n, "source"),
                Usage = Text(n, "usage"),
                NotUsage = Text(n, "notUsage"),
                Composition = Text(n, "composition"),
                Pitfalls = Text(n, "pitfalls"),
                Alternatives = Items(n, "alternatives", a => new AlternativeKnowledge
                {
                    Component = Req(a, "component"),
                    When = Text(a, "when") ?? new(),
                }),
                Examples = Strings(n, "examples"),
                Rules = Strings(n, "rules"),
                References = Strings(n, "references"),
            };
        }
    }

    private static BundleProvenance ReadProvenance(JsonElement e) => new()
    {
        Standard = Int(e, "standard"),
        ConformanceLevel = Req(e, "conformanceLevel"),
        Product = Req(e, "product"),
        Version = Req(e, "version"),
        Repository = Req(e, "repository"),
        SourceCommit = Opt(e, "sourceCommit"),
        Extractor = KnowledgeJsonReader.ReadExtractor(e.GetProperty("extractor")),
        Tool = KnowledgeJsonReader.ReadExtractor(e.GetProperty("tool")),
        ThemeContract = OptInt(e, "themeContract"),
        SinceBase = Opt(e, "sinceBase"),
    };

    private static BundleProduct ReadProduct(JsonElement e) => new()
    {
        Id = Req(e, "id"),
        Aliases = Strings(e, "aliases"),
        DisplayName = Req(e, "displayName"),
        Description = Text(e, "description") ?? new(),
        DefaultLanguage = Req(e, "defaultLanguage"),
        Languages = Strings(e, "languages"),
        Visibility = Req(e, "visibility"),
        CarrierPackage = Opt(e, "carrierPackage"),
        Groups = Items(e, "groups", group => new BundleGroup
        {
            Id = Req(group, "id"),
            Titles = Text(group, "titles") ?? new(),
        }),
        RelatedDocs = Items(e, "relatedDocs", link => new BundleLink
        {
            Title = Req(link, "title"),
            Url = Req(link, "url"),
        }),
    };
}
#endif
