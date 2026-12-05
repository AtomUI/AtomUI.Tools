namespace AtomUI.Tools.Agent.Knowledge;

/// <summary>Writes the compact, deterministic product knowledge bundle.</summary>
public static class BundleJsonWriter
{
    public static string Write(BundleDocument document)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        var o = new JsonOut(indented: false);
        o.BeginObject();
        o.Int("schemaVersion", document.SchemaVersion);
        WriteProvenance(o, document.Provenance);
        WriteProduct(o, document.Product);
        o.OptObjects("assemblies", Sorted(document.Assemblies, a => a.Name), (w, a) =>
        {
            w.Str("name", a.Name);
            w.OptStr("packageId", a.PackageId);
            w.OptObjects("xmlns", a.Xmlns, (x, uri) => KnowledgeJsonWriter.WriteXmlns(x, uri, bundle: true));
        });
        o.OptObjects("dependencies", Sorted(document.Dependencies, d => d.PackageId), (w, d) =>
        {
            w.Str("packageId", d.PackageId);
            w.Str("version", d.Version);
            w.OptStr("product", d.Product);
            w.OptStr("productVersion", d.ProductVersion);
        });
        var factsOnly = document.Provenance.ConformanceLevel == "L1";
        o.OptObjects("components", Sorted(document.Components, c => c.Id), (w, c) =>
            KnowledgeJsonWriter.WriteComponent(w, c, bundle: true, preserveEnglishSummary: factsOnly));
        o.OptObjects("dataTypes", Sorted(document.DataTypes, d => d.Id), (w, d) => KnowledgeJsonWriter.WriteDataType(w, d, bundle: true));
        o.OptObjects("enums", Sorted(document.Enums, e => e.Id), (w, e) => KnowledgeJsonWriter.WriteEnum(w, e, bundle: true));
        o.OptObjects("globalTokens", Sorted(document.GlobalTokens, t => t.Name), (w, t) => KnowledgeJsonWriter.WriteGlobalToken(w, t, bundle: true));
        o.OptObjects("standaloneControlTokens", Sorted(document.StandaloneControlTokens, t => t.Id),
            (w, t) => KnowledgeJsonWriter.WriteControlTokens(w, t, bundle: true));
        o.OptObjects("tokenVariants", document.TokenVariants, TokenValuesJson.WriteVariant);
        o.OptObjects("externalTokenValues", Sorted(document.ExternalTokenValues, t => t.TokenSet), (w, t) =>
        {
            w.Str("tokenSet", t.TokenSet);
            w.Str("product", t.Product);
            w.Str("productVersion", t.ProductVersion);
            w.OptStr("url", t.Url);
            if (t.Values.Count > 0)
            {
                TokenValuesJson.WriteTokenMap(w, "values", t.Values);
            }
        });
        o.OptObjects("externalTypes", Sorted(document.ExternalTypes, t => t.Id), (w, t) =>
        {
            w.Str("id", t.Id);
            w.Str("product", t.Product);
            w.Str("productVersion", t.ProductVersion);
            w.OptStr("url", t.Url);
        });
        o.OptObjects("guides", Sorted(document.Guides, g => g.Id), (w, g) =>
        {
            w.Str("id", g.Id);
            w.Str("kind", g.Kind);
            w.OptStr("version", g.Version);
            w.Str("source", g.Source);
            w.Text("content", g.Content);
            w.OptStrings("examples", g.Examples);
            w.OptStrings("references", g.References);
        });
        o.OptObjects("rules", Sorted(document.Rules, r => r.Id), (w, r) =>
        {
            w.Str("id", r.Id);
            w.Str("level", r.Level);
            w.Text("statement", r.Statement);
            w.OptStr("badExample", r.BadExample);
            w.OptStr("goodExample", r.GoodExample);
            w.OptStrings("references", r.References);
        });
        o.OptObjects("examples", Sorted(document.Examples, e => e.Id), (w, e) =>
        {
            w.Str("id", e.Id);
            w.Text("titles", e.Titles);
            w.OptObjects("files", e.Files, (f, file) =>
            {
                f.Str("path", file.Path);
                f.Str("language", file.Language);
                f.Str("content", file.Content);
            });
        });
        ExtensionJson.WriteDescriptors(o, document.ExtensionDescriptors, omitEmptyFields: true);
        ExtensionJson.WriteEntries(o, "extensions", document.Extensions);
        o.EndObject();
        o.Raw("\n");
        return o.ToString();
    }

    internal static void WriteNarrative(JsonOut o, ComponentKnowledge component)
    {
        if (component.NarrativeOf is { } owner)
        {
            o.Str("narrativeOf", owner);
            return;
        }

        if (component.Narrative is not { } narrative)
        {
            return;
        }

        o.Name("narrative");
        o.BeginObject();
        o.Str("source", narrative.Source);
        o.Text("usage", narrative.Usage);
        o.Text("notUsage", narrative.NotUsage);
        o.Text("composition", narrative.Composition);
        o.Text("pitfalls", narrative.Pitfalls);
        o.OptObjects("alternatives", narrative.Alternatives, (w, a) =>
        {
            w.Str("component", a.Component);
            w.Text("when", a.When);
        });
        o.OptStrings("examples", narrative.Examples);
        o.OptStrings("rules", narrative.Rules);
        o.OptStrings("references", narrative.References);
        o.EndObject();
    }

    private static void WriteProvenance(JsonOut o, BundleProvenance p)
    {
        o.Name("provenance");
        o.BeginObject();
        o.Int("standard", p.Standard);
        o.Str("conformanceLevel", p.ConformanceLevel);
        o.Str("product", p.Product);
        o.Str("version", p.Version);
        o.Str("repository", p.Repository);
        o.OptStr("sourceCommit", p.SourceCommit);
        KnowledgeJsonWriter.WriteExtractor(o, "extractor", p.Extractor);
        KnowledgeJsonWriter.WriteExtractor(o, "tool", p.Tool);
        if (p.ThemeContract is { } themeContract)
        {
            o.Int("themeContract", themeContract);
        }

        o.OptStr("sinceBase", p.SinceBase);
        o.EndObject();
    }

    private static void WriteProduct(JsonOut o, BundleProduct p)
    {
        o.Name("product");
        o.BeginObject();
        o.Str("id", p.Id);
        o.OptStrings("aliases", p.Aliases);
        o.Str("displayName", p.DisplayName);
        o.Text("description", p.Description);
        o.Str("defaultLanguage", p.DefaultLanguage);
        o.OptStrings("languages", p.Languages);
        o.Str("visibility", p.Visibility);
        o.OptStr("carrierPackage", p.CarrierPackage);
        o.OptObjects("groups", p.Groups, (w, group) =>
        {
            w.Str("id", group.Id);
            w.Text("titles", group.Titles);
        });
        o.OptObjects("relatedDocs", p.RelatedDocs, (w, link) =>
        {
            w.Str("title", link.Title);
            w.Str("url", link.Url);
        });
        o.EndObject();
    }

    private static List<T> Sorted<T>(List<T> values, Func<T, string> key)
        => values.OrderBy(key, StringComparer.Ordinal).ToList();
}
