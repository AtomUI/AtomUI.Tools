using System.Globalization;
using System.Text;

namespace AtomUI.Tools.Agent.Knowledge;

/// <summary>
/// Deterministic knowledge manifest writer. Depends on no JSON library so it can run inside a Roslyn analyzer host.
/// </summary>
public static class KnowledgeJsonWriter
{
    public static string Write(KnowledgeDocument document)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        var w = new JsonOut();
        w.BeginObject();
        w.Int("schemaVersion", document.SchemaVersion);
        w.Name("assembly");
        w.BeginObject();
        w.Str("name", document.Assembly.Name);
        w.OptStr("packageId", document.Assembly.PackageId);
        w.OptStr("version", document.Assembly.Version);
        w.EndObject();
        w.Name("extractor");
        w.BeginObject();
        w.Str("name", document.Extractor.Name);
        w.Str("version", document.Extractor.Version);
        w.EndObject();
        w.Objects("dependencies", document.Dependencies, (o, d) =>
        {
            o.Str("packageId", d.PackageId);
            o.Str("version", d.Version);
        });
        w.Objects("xmlns", document.Xmlns, (o, x) =>
        {
            o.Str("uri", x.Uri);
            o.OptStr("prefix", x.Prefix);
            o.Strings("clrNamespaces", x.ClrNamespaces);
        });
        w.Objects("components", document.Components, (o, c) => WriteComponent(o, c, document.TokenAlgorithms));
        w.Objects("dataTypes", document.DataTypes, WriteDataType);
        w.Objects("enums", document.Enums, WriteEnum);
        w.Objects("globalTokens", document.GlobalTokens, (o, t) =>
        {
            o.Str("name", t.Name);
            o.Str("layer", t.Layer);
            o.Str("type", t.Type);
            o.OptStr("summary", t.Summary);
            o.OptStr("expression", t.Expression);
            WriteValues(o, t.Values, document.TokenAlgorithms);
        });
        w.Strings("tokenAlgorithms", document.TokenAlgorithms);
        w.EndObject();
        w.Raw("\n");
        return w.ToString();
    }

    private static void WriteComponent(JsonOut o, ComponentKnowledge c, List<string> algorithms)
    {
        o.Str("id", c.Id);
        o.Str("name", c.Name);
        o.Str("kind", c.Kind);
        o.Str("category", c.Category);
        o.OptStr("group", c.Group);
        o.Str("namespace", c.Namespace);
        o.OptStr("summary", c.Summary);
        o.Strings("baseTypes", c.BaseTypes);
        o.Strings("nameConflicts", c.NameConflicts);
        o.OptStr("contentProperty", c.ContentProperty);
        o.Objects("properties", c.Properties, WriteProperty);
        o.Objects("events", c.Events, (e, ev) =>
        {
            e.Str("id", ev.Id);
            e.Str("name", ev.Name);
            e.Str("kind", ev.Kind);
            e.Str("argsType", ev.ArgsType);
            e.Bool("cancelable", ev.Cancelable);
            e.Str("declaredBy", ev.DeclaredBy);
            e.OptStr("summary", ev.Summary);
        });
        o.Objects("methods", c.Methods, (e, m) =>
        {
            e.Str("id", m.Id);
            e.Str("name", m.Name);
            e.Bool("static", m.Static);
            e.Str("signature", m.Signature);
            e.Str("declaredBy", m.DeclaredBy);
            e.OptStr("summary", m.Summary);
        });
        o.Objects("itemData", c.ItemData, (e, i) =>
        {
            e.Str("itemsProperty", i.ItemsProperty);
            e.Str("dataType", i.DataType);
            e.Strings("implementations", i.Implementations);
        });
        o.Objects("pseudoClasses", c.PseudoClasses, (e, p) =>
        {
            e.Str("name", p.Name);
            e.OptStr("summary", p.Summary);
        });
        o.Objects("semanticParts", c.SemanticParts, (e, s) =>
        {
            e.Str("name", s.Name);
            e.Str("selectorClass", s.SelectorClass);
            e.OptStr("styleType", s.StyleType);
            e.OptStr("contractType", s.ContractType);
            e.OptStr("cardinality", s.Cardinality);
            e.OptStr("customization", s.Customization);
            e.Bool("crossVisualRoot", s.CrossVisualRoot);
            e.Bool("runtimeCreated", s.RuntimeCreated);
            e.OptStr("since", s.Since);
        });
        o.Objects("templateParts", c.TemplateParts, (e, t) =>
        {
            e.Str("name", t.Name);
            e.Str("type", t.Type);
            e.Str("stability", t.Stability);
        });
        if (c.ControlTokens is { } tokens)
        {
            o.Name("controlTokens");
            o.BeginObject();
            o.Str("identity", tokens.Identity);
            o.Str("kindType", tokens.KindType);
            o.Objects("tokens", tokens.Tokens, (e, t) =>
            {
                e.Str("name", t.Name);
                e.Str("type", t.Type);
                e.OptStr("summary", t.Summary);
                e.OptStr("expression", t.Expression);
                WriteValues(e, t.Values, algorithms);
            });
            o.EndObject();
        }

        WriteObsolete(o, c.Obsolete);
    }

    private static void WriteProperty(JsonOut o, PropertyKnowledge p)
    {
        o.Str("id", p.Id);
        o.Str("name", p.Name);
        o.Str("kind", p.Kind);
        o.Str("type", p.Type);
        o.Str("declaredBy", p.DeclaredBy);
        o.Str("access", p.Access);
        o.OptStr("bindingMode", p.BindingMode);
        o.Bool("inherits", p.Inherits);
        o.Objects("defaults", p.Defaults, (e, d) =>
        {
            e.Str("source", d.Source);
            e.OptStr("value", d.Value);
            e.OptStr("condition", d.Condition);
            e.OptStr("tokenRef", d.TokenRef);
        });
        o.OptStr("templateOf", p.TemplateOf);
        o.Strings("dependsOn", p.DependsOn);
        o.OptStr("summary", p.Summary);
        o.OptStr("since", p.Since);
        WriteObsolete(o, p.Obsolete);
    }

    private static void WriteDataType(JsonOut o, DataTypeKnowledge d)
    {
        o.Str("id", d.Id);
        o.Str("name", d.Name);
        o.Str("kind", d.Kind);
        o.Str("namespace", d.Namespace);
        o.OptStr("summary", d.Summary);
        o.Objects("properties", d.Properties, WriteProperty);
        o.Strings("implements", d.Implements);
    }

    private static void WriteEnum(JsonOut o, EnumKnowledge e)
    {
        o.Str("id", e.Id);
        o.Str("name", e.Name);
        o.Str("namespace", e.Namespace);
        o.Bool("flags", e.Flags);
        o.OptStr("summary", e.Summary);
        o.Objects("members", e.Members, (m, v) =>
        {
            m.Str("id", v.Id);
            m.Str("name", v.Name);
            m.Long("value", v.Value);
            m.OptStr("summary", v.Summary);
        });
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

    private static void WriteValues(JsonOut o, List<TokenValueKnowledge> values, List<string> algorithms)
    {
        if (values.Count == 0)
        {
            return;
        }

        var ordered = new List<TokenValueKnowledge>(values.Count);
        foreach (var algorithm in algorithms)
        {
            foreach (var value in values)
            {
                if (string.Equals(value.Algorithm, algorithm, StringComparison.Ordinal))
                {
                    ordered.Add(value);
                }
            }
        }

        foreach (var value in values)
        {
            if (!algorithms.Contains(value.Algorithm))
            {
                ordered.Add(value);
            }
        }

        o.Name("values");
        o.BeginObject();
        foreach (var value in ordered)
        {
            o.Str(value.Algorithm, value.Value);
        }

        o.EndObject();
    }

    private sealed class JsonOut
    {
        private readonly StringBuilder _sb = new StringBuilder();
        private readonly List<int> _counts = new List<int>();
        private bool _afterName;

        public override string ToString() => _sb.ToString();

        public void Raw(string text) => _sb.Append(text);

        public void BeginObject() => Begin('{');

        public void EndObject() => End('}');

        public void BeginArray() => Begin('[');

        public void EndArray() => End(']');

        public void Name(string name)
        {
            Separate();
            AppendString(name);
            _sb.Append(": ");
            _afterName = true;
        }

        public void Str(string name, string value)
        {
            Name(name);
            Value(value);
        }

        public void OptStr(string name, string? value)
        {
            if (value is not null)
            {
                Str(name, value);
            }
        }

        public void Bool(string name, bool value)
        {
            Name(name);
            Scalar(value ? "true" : "false");
        }

        public void Int(string name, int value)
        {
            Name(name);
            Scalar(value.ToString(CultureInfo.InvariantCulture));
        }

        public void Long(string name, long value)
        {
            Name(name);
            Scalar(value.ToString(CultureInfo.InvariantCulture));
        }

        public void Strings(string name, List<string> values)
        {
            Name(name);
            BeginArray();
            foreach (var value in values)
            {
                Separate();
                Value(value);
            }

            EndArray();
        }

        public void Objects<T>(string name, List<T> items, Action<JsonOut, T> write)
        {
            Name(name);
            BeginArray();
            foreach (var item in items)
            {
                Separate();
                BeginObject();
                write(this, item);
                EndObject();
            }

            EndArray();
        }

        private void Value(string value)
        {
            _afterName = false;
            AppendString(value);
        }

        private void Scalar(string text)
        {
            _afterName = false;
            _sb.Append(text);
        }

        private void Begin(char open)
        {
            _afterName = false;
            _sb.Append(open);
            _counts.Add(0);
        }

        private void End(char close)
        {
            var count = _counts[_counts.Count - 1];
            _counts.RemoveAt(_counts.Count - 1);
            if (count > 0)
            {
                _sb.Append('\n');
                _sb.Append(' ', _counts.Count * 2);
            }

            _sb.Append(close);
        }

        // Writes the separator and indentation before a new member or array element.
        private void Separate()
        {
            if (_afterName || _counts.Count == 0)
            {
                return;
            }

            var depth = _counts.Count;
            if (_counts[depth - 1] > 0)
            {
                _sb.Append(',');
            }

            _counts[depth - 1]++;
            _sb.Append('\n');
            _sb.Append(' ', depth * 2);
        }

        private void AppendString(string value)
        {
            _sb.Append('"');
            foreach (var ch in value)
            {
                switch (ch)
                {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    case '\b': _sb.Append("\\b"); break;
                    case '\f': _sb.Append("\\f"); break;
                    default:
                        if (ch < 0x20)
                        {
                            _sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            _sb.Append(ch);
                        }

                        break;
                }
            }

            _sb.Append('"');
        }
    }
}
