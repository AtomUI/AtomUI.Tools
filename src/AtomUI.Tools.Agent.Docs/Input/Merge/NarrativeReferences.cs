using System.Text.RegularExpressions;
using AtomUI.Tools.Agent.Knowledge;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace AtomUI.Tools.Agent.Docs.Input.Merge;

internal sealed class NarrativeReferences
{
    private readonly Dictionary<string, List<Symbol>> _symbols = new(StringComparer.Ordinal);
    private readonly HashSet<string> _packages;
    private readonly HashSet<string> _prefixes;
    private readonly BundleDocument _bundle;
    private readonly Dictionary<(string Id, string Assembly), (string Product, string Version)> _external = [];

    private sealed record Symbol(string Id, string Assembly, string? Replacement);

    public NarrativeReferences(BundleDocument bundle, IReadOnlyList<DependencyBundle> dependencies)
    {
        _bundle = bundle;
        _packages = bundle.Assemblies.Select(a => a.PackageId).OfType<string>()
            .Concat(bundle.Dependencies.Select(d => d.PackageId)).ToHashSet(StringComparer.Ordinal);
        _prefixes = bundle.Assemblies.Concat(dependencies.SelectMany(d => d.Document.Assemblies))
            .SelectMany(a => a.Xmlns).Select(x => x.Prefix).OfType<string>().ToHashSet(StringComparer.Ordinal);
        AddBundle(bundle, _ => true, external: false);
        foreach (var dependency in dependencies)
            AddBundle(dependency.Document, dependency.Owns, external: true);
    }

    public IEnumerable<string> Read(string markdown, string path, int offset, ComponentKnowledge? context = null,
        List<string>? rules = null, List<string>? examples = null)
    {
        foreach (var code in Markdown.Parse(markdown).Descendants<CodeInline>())
        {
            var text = code.Content;
            if (rules is not null && Regex.IsMatch(text, @"^R-[A-Z0-9-]+$"))
            {
                NarrativeMerge.AddDistinct(rules, [text]);
                continue;
            }

            if (examples is not null && (text == "setup-program" || text.StartsWith("example:", StringComparison.Ordinal)))
            {
                NarrativeMerge.AddDistinct(examples, [text == "setup-program" ? text : text[8..].Trim()]);
                continue;
            }

            if (_packages.Contains(text) || _prefixes.Contains(text.TrimEnd(':')) || text is "Program.cs" or "App" or "ControlTheme" or "AXAML" or "XAML")
                continue;
            if (!_symbols.TryGetValue(text, out var candidates))
            {
                // Language keywords, literal snippets, file names and platform namespaces can share inline code.
                if (Regex.IsMatch(text, @"^(?:[TPMEF]:.+|[a-z][a-z0-9-]*:[A-Z]\w*|[A-Z]\w*(?:\.[A-Z]\w*)*)$"))
                    throw new InvalidDataException($"'{path}':{code.Line + offset + 1}:{code.Column + 1}: unknown API reference '{text}'.");
                continue;
            }

            var matches = candidates.Distinct().ToArray();
            if (matches.Length > 1 && context is not null)
            {
                var scoped = matches.Where(m => m.Assembly == context.Assembly).ToArray();
                if (scoped.Length > 0)
                    matches = scoped;
            }
            if (matches.Length != 1)
                throw new InvalidDataException($"'{path}':{code.Line + offset + 1}:{code.Column + 1}: ambiguous '{text}': {string.Join(", ", matches.Select(m => $"{m.Id} ({m.Assembly})"))}.");
            var match = matches[0];
            if (match.Replacement is { } replacement)
                throw new InvalidDataException($"'{path}':{code.Line + offset + 1}:{code.Column + 1}: '{text}' is obsolete. {replacement}");
            if (_external.TryGetValue((match.Id, match.Assembly), out var target))
            {
                var existing = _bundle.ExternalTypes.FirstOrDefault(t => t.Id == match.Id);
                if (existing is null)
                    _bundle.ExternalTypes.Add(new ExternalTypeKnowledge { Id = match.Id, Product = target.Product, ProductVersion = target.Version });
                else if (existing.Product != target.Product || existing.ProductVersion != target.Version)
                    throw new InvalidDataException($"'{path}': incompatible dependency links for '{match.Id}'.");
            }

            yield return match.Id;
        }
    }

    private void AddBundle(BundleDocument bundle, Func<string?, bool> owns, bool external)
    {
        foreach (var c in bundle.Components.Where(c => owns(c.Assembly)))
        {
            var assembly = c.Assembly ?? "";
            Register(c.Id, c.Name, assembly, c.Obsolete);
            var namespaces = bundle.Assemblies.FirstOrDefault(a => a.Name == assembly)?.Xmlns ?? [];
            foreach (var xmlns in namespaces.Where(x => x.Prefix is not null && x.ClrNamespaces.Contains(c.Namespace)))
                Add($"{xmlns.Prefix}:{c.Name}", new Symbol(c.Id, assembly, c.Obsolete?.Replacement ?? c.Obsolete?.Message));
            foreach (var property in c.Properties)
                Register(external ? c.Id : property.Id, $"{c.Name}.{property.Name}", assembly, property.Obsolete,
                    external ? property.Id : null);
            foreach (var e in c.Events)
                Register(external ? c.Id : e.Id, $"{c.Name}.{e.Name}", assembly, null, external ? e.Id : null);
            foreach (var m in c.Methods)
                Register(external ? c.Id : m.Id, $"{c.Name}.{m.Name}", assembly, null, external ? m.Id : null);
            TrackExternal(c.Id, assembly);
            if (c.ControlTokens is { } set)
            {
                AddTokenSet(set, assembly);
                TrackExternal(set.Id, assembly);
            }
        }
        foreach (var t in bundle.DataTypes.Where(t => owns(t.Assembly)))
        {
            var assembly = t.Assembly ?? "";
            Register(t.Id, t.Name, assembly, null);
            TrackExternal(t.Id, assembly);
            foreach (var p in t.Properties)
                Register(external ? t.Id : p.Id, $"{t.Name}.{p.Name}", assembly, p.Obsolete, external ? p.Id : null);
        }
        foreach (var e in bundle.Enums.Where(e => owns(e.Assembly)))
        {
            var assembly = e.Assembly ?? "";
            Register(e.Id, e.Name, assembly, null);
            TrackExternal(e.Id, assembly);
            foreach (var member in e.Members)
                Register(external ? e.Id : member.Id, $"{e.Name}.{member.Name}", assembly, null, external ? member.Id : null);
        }

        foreach (var set in bundle.StandaloneControlTokens.Where(s => owns(s.Assembly)))
        {
            AddTokenSet(set, set.Assembly ?? "");
            TrackExternal(set.Id, set.Assembly ?? "");
        }

        void TrackExternal(string id, string assembly)
        {
            if (external && !_external.TryAdd((id, assembly), (bundle.Product.Id, bundle.Provenance.Version)) &&
                _external[(id, assembly)] != (bundle.Product.Id, bundle.Provenance.Version))
            {
                // A reference to the assembly then has multiple versioned targets.
                Add(id, new Symbol(id, assembly + "@" + bundle.Provenance.Version, null));
            }
        }
    }

    public void ValidateExample(BundleExample example, string path)
    {
        foreach (var file in example.Files)
        {
            if (file.Language == "axaml")
            {
                var tree = System.Xml.Linq.XDocument.Parse(file.Content);
                foreach (var element in tree.Descendants())
                {
                    var type = element.Name.LocalName;
                    RejectObsolete(type);
                    foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
                        RejectObsolete($"{type}.{attribute.Name.LocalName}");
                }
            }
            else if (file.Language == "csharp")
            {
                var syntax = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(file.Content).GetRoot();
                foreach (var member in syntax.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MemberAccessExpressionSyntax>())
                {
                    RejectObsolete(member.ToString());
                }
            }
        }

        void RejectObsolete(string name)
        {
            if (_symbols.TryGetValue(name, out var matches) && matches.Count != 0 && matches.All(m => m.Replacement is not null))
                throw new InvalidDataException($"'{path}': example '{example.Id}' uses obsolete API '{name}'.");
        }
    }

    private void AddTokenSet(ControlTokensKnowledge set, string assembly)
    {
        var shortName = set.Id.Split('.').Last();
        Register(set.Id, shortName, assembly, null);
        foreach (var token in set.Tokens)
            Add($"{shortName}.{token.Name}", new Symbol(set.Id, assembly, null));
        if (set.KindType is { } kind)
        {
            var kindName = kind.Split('.').Last();
            foreach (var token in set.Tokens)
                Add($"{kindName}.{token.Name}", new Symbol(set.Id, assembly, null));
        }
    }

    private void Register(string id, string shortName, string assembly, ObsoleteKnowledge? obsolete, string? original = null)
    {
        var symbol = new Symbol(id, assembly, obsolete?.Replacement ?? obsolete?.Message);
        Add(shortName, symbol);
        Add(original ?? id, symbol);
        Add((original ?? id).Length > 2 ? (original ?? id)[2..] : id, symbol);
    }

    private void Add(string name, Symbol symbol)
    {
        if (!_symbols.TryGetValue(name, out var matches))
            _symbols.Add(name, matches = []);
        matches.Add(symbol);
    }
}
