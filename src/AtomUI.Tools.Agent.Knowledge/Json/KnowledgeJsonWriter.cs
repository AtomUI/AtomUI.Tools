namespace AtomUI.Tools.Agent.Knowledge;

/// <summary>Writes a deterministic, dependency-free knowledge manifest for the analyzer host.</summary>
public static class KnowledgeJsonWriter
{
    public static string Write(KnowledgeDocument document)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        var w = new JsonOut(indented: true);
        w.BeginObject();
        w.Int("schemaVersion", document.SchemaVersion);
        w.Int("standard", document.Standard);
        w.Name("assembly");
        w.BeginObject();
        w.Str("name", document.Assembly.Name);
        w.OptStr("packageId", document.Assembly.PackageId);
        w.OptStr("version", document.Assembly.Version);
        w.EndObject();
        WriteExtractor(w, "extractor", document.Extractor);
        w.Objects("dependencies", document.Dependencies, (o, d) =>
        {
            o.Str("packageId", d.PackageId);
            o.Str("version", d.Version);
        });
        Items(w, "xmlns", document.Xmlns, (o, x) => WriteXmlns(o, x, bundle: false), bundle: false);
        w.Objects("components", document.Components, (o, c) => WriteComponent(o, c, bundle: false));
        w.Objects("dataTypes", document.DataTypes, (o, d) => WriteDataType(o, d, bundle: false));
        w.Objects("enums", document.Enums, (o, e) => WriteEnum(o, e, bundle: false));
        w.Objects("globalTokens", document.GlobalTokens, (o, t) => WriteGlobalToken(o, t, bundle: false));
        w.OptObjects("standaloneControlTokens", document.StandaloneControlTokens.OrderBy(set => set.Id, StringComparer.Ordinal).ToList(),
            (o, set) => WriteControlTokens(o, set, bundle: false));
        ExtensionJson.WriteDescriptors(w, document.ExtensionDescriptors);
        ExtensionJson.WriteEntries(w, "extensions", document.Extensions);
        w.EndObject();
        w.Raw("\n");
        return w.ToString();
    }

    internal static void WriteExtractor(JsonOut o, string property, ExtractorKnowledge extractor)
    {
        o.Name(property);
        o.BeginObject();
        o.Str("name", extractor.Name);
        o.Str("version", extractor.Version);
        o.EndObject();
    }

    internal static void WriteXmlns(JsonOut o, XmlnsKnowledge xmlns, bool bundle)
    {
        o.Str("uri", xmlns.Uri);
        o.OptStr("prefix", xmlns.Prefix);
        Strings(o, "clrNamespaces", xmlns.ClrNamespaces, bundle);
    }

    internal static void WriteComponent(JsonOut o, ComponentKnowledge c, bool bundle, bool preserveEnglishSummary = false)
    {
        WriteEntryId(o, c.Id, c.Assembly, bundle);
        o.Str("name", c.Name);
        o.Str("kind", c.Kind);
        o.Str("category", c.Category);
        o.OptStr("group", c.Group);
        o.Str("namespace", c.Namespace);
        // A localized component introduction can come from narrative rather than XML.
        var english = bundle && !preserveEnglishSummary && c.LocalizedSummary is { Count: > 0 } ? null : c.Summary;
        WriteSummary(o, english, c.LocalizedSummary, bundle);
        Strings(o, "baseTypes", c.BaseTypes, bundle);
        Strings(o, "nameConflicts", c.NameConflicts, bundle);
        o.OptStr("contentProperty", c.ContentProperty);
        Items(o, "properties", c.Properties, (e, p) => WriteProperty(e, p, bundle), bundle);
        Items(o, "events", c.Events, (e, ev) =>
        {
            e.Str("id", ev.Id);
            e.Str("name", ev.Name);
            e.Str("kind", ev.Kind);
            e.Str("argsType", ev.ArgsType);
            e.Bool("cancelable", ev.Cancelable);
            e.Str("declaredBy", ev.DeclaredBy);
            WriteSummary(e, ev.Summary, ev.LocalizedSummary, bundle);
            WriteBundleSince(e, ev.Since, bundle);
        }, bundle);
        Items(o, "methods", c.Methods, (e, m) =>
        {
            e.Str("id", m.Id);
            e.Str("name", m.Name);
            e.Bool("static", m.Static);
            e.Str("signature", m.Signature);
            e.Str("declaredBy", m.DeclaredBy);
            WriteSummary(e, m.Summary, m.LocalizedSummary, bundle);
            WriteBundleSince(e, m.Since, bundle);
        }, bundle);
        Items(o, "itemData", c.ItemData, (e, i) =>
        {
            e.Str("itemsProperty", i.ItemsProperty);
            e.Str("dataType", i.DataType);
            Strings(e, "implementations", i.Implementations, bundle);
        }, bundle);
        Items(o, "pseudoClasses", c.PseudoClasses, (e, p) =>
        {
            e.Str("name", p.Name);
            WriteSummary(e, p.Summary, p.LocalizedSummary, bundle);
        }, bundle);
        Items(o, "semanticParts", c.SemanticParts, (e, s) =>
        {
            e.Str("name", s.Name);
            e.OptStr("selectorClass", s.SelectorClass);
            e.OptStr("styleType", s.StyleType);
            e.OptStr("contractType", s.ContractType);
            e.OptStr("cardinality", s.Cardinality);
            e.OptStr("customization", s.Customization);
            e.Bool("crossVisualRoot", s.CrossVisualRoot);
            e.Bool("runtimeCreated", s.RuntimeCreated);
            if (bundle)
            {
                e.Text("summary", s.LocalizedSummary);
            }

            e.OptStr("since", s.Since);
        }, bundle);
        Items(o, "templateParts", c.TemplateParts, (e, t) =>
        {
            e.Str("name", t.Name);
            e.Str("type", t.Type);
            e.Str("stability", t.Stability);
        }, bundle);
        if (c.AbstractTemplate is { } template)
        {
            o.Name("abstractTemplate");
            o.BeginObject();
            o.Str("theme", template.Theme);
            o.Name("root");
            o.BeginObject();
            WriteTemplateNode(o, template.Root);
            o.EndObject();
            o.EndObject();
        }

        if (c.ControlTokens is { } tokens)
        {
            o.Name("controlTokens");
            o.BeginObject();
            WriteControlTokens(o, tokens, bundle);
            o.EndObject();
        }

        WriteBundleSince(o, c.Since, bundle);
        WriteObsolete(o, c.Obsolete);
        ExtensionJson.WriteEntries(o, "extensions", c.Extensions);
        if (bundle)
        {
            BundleJsonWriter.WriteNarrative(o, c);
        }
    }

    internal static void WriteControlTokens(JsonOut o, ControlTokensKnowledge tokens, bool bundle)
    {
        o.Str("id", tokens.Id);
        if (bundle)
        {
            o.OptStr("assembly", tokens.Assembly);
        }

        o.OptStr("identity", tokens.Identity);
        o.OptStr("kindType", tokens.KindType);
        Items(o, "tokens", tokens.Tokens, (e, t) =>
        {
            e.Str("name", t.Name);
            e.Str("type", t.Type);
            WriteSummary(e, t.Summary, t.LocalizedSummary, bundle);
            WriteBundleSince(e, t.Since, bundle);
            if (bundle)
            {
                TokenValuesJson.WriteValues(e, "values", t.Values);
            }
        }, bundle);
    }

    internal static void WriteDataType(JsonOut o, DataTypeKnowledge d, bool bundle)
    {
        WriteEntryId(o, d.Id, d.Assembly, bundle);
        o.Str("name", d.Name);
        o.Str("kind", d.Kind);
        o.Str("namespace", d.Namespace);
        WriteSummary(o, d.Summary, d.LocalizedSummary, bundle);
        Items(o, "properties", d.Properties, (e, p) => WriteProperty(e, p, bundle), bundle);
        Strings(o, "implements", d.Implements, bundle);
        WriteBundleSince(o, d.Since, bundle);
    }

    internal static void WriteEnum(JsonOut o, EnumKnowledge e, bool bundle)
    {
        WriteEntryId(o, e.Id, e.Assembly, bundle);
        o.Str("name", e.Name);
        o.Str("namespace", e.Namespace);
        o.Bool("flags", e.Flags);
        WriteSummary(o, e.Summary, e.LocalizedSummary, bundle);
        Items(o, "members", e.Members, (m, v) =>
        {
            m.Str("id", v.Id);
            m.Str("name", v.Name);
            m.Long("value", v.Value);
            WriteSummary(m, v.Summary, v.LocalizedSummary, bundle);
            WriteBundleSince(m, v.Since, bundle);
        }, bundle);
        WriteBundleSince(o, e.Since, bundle);
    }

    internal static void WriteGlobalToken(JsonOut o, GlobalTokenKnowledge t, bool bundle)
    {
        o.Str("name", t.Name);
        if (bundle)
        {
            o.OptStr("assembly", t.Assembly);
        }

        o.Str("layer", t.Layer);
        o.Str("type", t.Type);
        WriteSummary(o, t.Summary, t.LocalizedSummary, bundle);
        WriteBundleSince(o, t.Since, bundle);
        if (bundle)
        {
            TokenValuesJson.WriteValues(o, "values", t.Values);
        }
    }

    private static void WriteTemplateNode(JsonOut o, TemplateNodeKnowledge node)
    {
        o.Str("type", node.Type);
        o.OptStr("name", node.Name);
        o.OptStr("stability", node.Stability);
        o.OptBool("truncated", node.Truncated);
        o.OptObjects("children", node.Children, WriteTemplateNode);
    }

    private static void WriteProperty(JsonOut o, PropertyKnowledge p, bool bundle)
    {
        o.Str("id", p.Id);
        o.Str("name", p.Name);
        o.Str("kind", p.Kind);
        o.Str("type", p.Type);
        o.Str("declaredBy", p.DeclaredBy);
        o.Str("access", p.Access);
        o.OptStr("bindingMode", p.BindingMode);
        o.Bool("inherits", p.Inherits);
        Items(o, "defaults", p.Defaults, (e, d) =>
        {
            e.Str("source", d.Source);
            e.OptStr("value", d.Value);
            e.OptStr("condition", d.Condition);
            e.OptStr("tokenRef", d.TokenRef);
        }, bundle);
        o.OptStr("attachedTargetType", p.AttachedTargetType);
        o.OptStr("templateOf", p.TemplateOf);
        Strings(o, "dependsOn", p.DependsOn, bundle);
        WriteSummary(o, p.Summary, p.LocalizedSummary, bundle);
        o.OptStr("since", p.Since);
        WriteObsolete(o, p.Obsolete);
    }

    private static void WriteObsolete(JsonOut o, ObsoleteKnowledge? obsolete)
    {
        if (obsolete is null)
        {
            return;
        }

        o.Name("obsolete");
        o.BeginObject();
        o.Str("message", obsolete.Message);
        o.OptStr("replacement", obsolete.Replacement);
        o.EndObject();
    }

    private static void WriteEntryId(JsonOut o, string id, string? assembly, bool bundle)
    {
        o.Str("id", id);
        if (bundle)
        {
            o.OptStr("assembly", assembly);
        }
    }

    private static void WriteBundleSince(JsonOut o, string? since, bool bundle)
    {
        if (bundle)
        {
            o.OptStr("since", since);
        }
    }

    private static void WriteSummary(JsonOut o, string? english, LocalizedText? localized, bool bundle)
    {
        if (bundle)
        {
            o.Text("summary", localized, english);
        }
        else
        {
            o.OptStr("summary", english);
        }
    }

    private static void Strings(JsonOut o, string name, List<string> values, bool bundle)
    {
        if (!bundle || values.Count > 0)
        {
            o.Strings(name, values);
        }
    }

    private static void Items<T>(JsonOut o, string name, List<T> values, Action<JsonOut, T> write, bool bundle)
    {
        if (!bundle || values.Count > 0)
        {
            o.Objects(name, values, write);
        }
    }
}
