using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Contributors;

/// <summary>
/// Product identity and package knowledge (K1, K2, K4): <c>assembly</c>, <c>extractor</c>, <c>dependencies</c> and <c>xmlns</c>.
/// </summary>
internal sealed class AssemblyContributor : IKnowledgeContributor
{
    /// <summary>
    /// Compile-time only tooling referenced with <c>PrivateAssets="all"</c>; never a package dependency: every
    /// <c>AtomUI.Tools.Agent.*</c> assembly (the conditional annotations, the knowledge model and this package's <c>lib/</c>
    /// compile reference provided for product generators).
    /// </summary>
    private const string ToolingAssemblyPrefix = "AtomUI.Tools.Agent.";

    public string Id => "builtin.assembly";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var compilation = context.Compilation;
        var document = knowledge.Document;

        document.Assembly = new AssemblyKnowledge
        {
            Name = compilation.AssemblyName ?? "",
            PackageId = context.Options.PackageId,
            Version = context.Options.Version,
        };

        // The extractor is the shared base algorithm, not the concrete (product) generator deriving from it.
        var extractor = typeof(AgentKnowledgeGenerator).Assembly.GetName();
        document.Extractor = new ExtractorKnowledge
        {
            Name = extractor.Name ?? "",
            Version = extractor.Version is null ? "" : SymbolIds.FormatVersion(extractor.Version),
        };

        document.Dependencies.AddRange(CollectDependencies(compilation, context.Options.DependencyPrefixes));
        document.Xmlns.AddRange(CollectXmlns(compilation, new WellKnownTypes(compilation)));
    }

    private static IEnumerable<DependencyKnowledge> CollectDependencies(Compilation compilation, IReadOnlyList<string> prefixes)
    {
        var dependencies = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            var name = assembly.Identity.Name;
            if (name.StartsWith(ToolingAssemblyPrefix, StringComparison.Ordinal)
                || !prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
                || dependencies.ContainsKey(name))
            {
                continue;
            }

            dependencies.Add(name, SymbolIds.FormatVersion(assembly.Identity.Version));
        }

        return dependencies.Select(d => new DependencyKnowledge { PackageId = d.Key, Version = d.Value });
    }

    private static IEnumerable<XmlnsKnowledge> CollectXmlns(Compilation compilation, WellKnownTypes types)
    {
        var namespaces = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        var prefixes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (WellKnownTypes.Is(attribute, types.XmlnsDefinitionAttribute)
                && TryGetStringPair(attribute, out var uri, out var clrNamespace))
            {
                if (!namespaces.TryGetValue(uri, out var set))
                {
                    set = new SortedSet<string>(StringComparer.Ordinal);
                    namespaces.Add(uri, set);
                }

                set.Add(clrNamespace);
            }
            else if (WellKnownTypes.Is(attribute, types.XmlnsPrefixAttribute)
                     && TryGetStringPair(attribute, out var prefixUri, out var prefix)
                     && !prefixes.ContainsKey(prefixUri))
            {
                prefixes.Add(prefixUri, prefix);
            }
        }

        return namespaces.Select(entry => new XmlnsKnowledge
        {
            Uri = entry.Key,
            Prefix = prefixes.TryGetValue(entry.Key, out var prefix) ? prefix : null,
            ClrNamespaces = entry.Value.ToList(),
        });
    }

    private static bool TryGetStringPair(AttributeData attribute, out string first, out string second)
    {
        first = "";
        second = "";
        var arguments = attribute.ConstructorArguments;
        if (arguments.Length < 2
            || arguments[0].Value is not string a || a.Length == 0
            || arguments[1].Value is not string b || b.Length == 0)
        {
            return false;
        }

        first = a;
        second = b;
        return true;
    }
}
