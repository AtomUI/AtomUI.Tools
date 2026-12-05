using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Docs.Input.Merge;

internal static class BundleBuilder
{
    public static BundleDocument Build(MergeProduct product, AgentConfig repository, MergeOptions options, LibraryReader library,
        IReadOnlyDictionary<string, BundleDocument> completed, TextWriter diagnostics)
    {
        var input = product.Input;
        var config = input.Config;
        if (product.Latest is { } latest)
        {
            var owner = library.ReadBundle(latest).Provenance.Repository;
            if (!owner.Equals(repository.Repository, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Product '{config.Id}' belongs to '{owner}' in '{latest.Bundle}', but the input declares '{repository.Repository}'.");
        }

        var baseline = product.SinceBase is { } prior ? library.ReadBundle(prior) : null;
        var languages = config.Languages.OrderBy(l => l == config.DefaultLanguage ? 0 : 1).ToList();
        var bundle = new BundleDocument
        {
            Provenance = new BundleProvenance
            {
                Standard = repository.Standard, ConformanceLevel = config.Level, Product = config.Id,
                Version = input.Version.ToString(), Repository = repository.Repository, SourceCommit = options.SourceCommit,
                Extractor = input.Manifests[0].Extractor,
                Tool = new ExtractorKnowledge { Name = "atomui-agent-docs", Version = ToolVersion() }
            },
            Product = new BundleProduct
            {
                Id = config.Id, Aliases = [.. config.Aliases], DisplayName = config.DisplayName, Languages = languages,
                Description = Localize(config.Description, languages), DefaultLanguage = config.DefaultLanguage,
                Visibility = config.Visibility, CarrierPackage = config.CarrierPackage,
                Groups = config.Groups.ValueKind == JsonValueKind.Object
                    ? config.Groups.EnumerateObject().Select(g => new BundleGroup { Id = g.Name, Titles = Localize(g.Value, languages) }).ToList() : [],
                RelatedDocs = config.RelatedDocs.ValueKind == JsonValueKind.Array
                    ? config.RelatedDocs.EnumerateArray().Select(link => new BundleLink { Title = link[0].GetString()!, Url = link[1].GetString()! }).ToList() : []
            }
        };
        var descriptors = new Dictionary<string, (ExtensionDescriptorKnowledge Definition, string Assembly)>(StringComparer.Ordinal);
        var extensions = new Dictionary<string, Dictionary<string, (ExtensionFieldValueKnowledge Field, string Assembly)>>(StringComparer.Ordinal);
        var externalTypes = new List<(EnumKnowledge Enum, string Assembly)>();
        foreach (var manifest in input.Manifests)
        {
            var assembly = manifest.Assembly;
            bundle.Assemblies.Add(new BundleAssembly { Name = assembly.Name, PackageId = assembly.PackageId, Version = assembly.Version, Xmlns = manifest.Xmlns });
            foreach (var c in manifest.Components) c.Assembly = assembly.Name;
            foreach (var d in manifest.DataTypes) d.Assembly = assembly.Name;
            foreach (var e in manifest.Enums)
            {
                e.Assembly = assembly.Name;
                if (e.Id.Contains('@'))
                    externalTypes.Add((e, assembly.Name));
            }
            foreach (var t in manifest.GlobalTokens) t.Assembly = assembly.Name;
            foreach (var t in manifest.StandaloneControlTokens) t.Assembly = assembly.Name;
            bundle.Components.AddRange(manifest.Components);
            bundle.DataTypes.AddRange(manifest.DataTypes);
            bundle.Enums.AddRange(manifest.Enums.Where(e => !e.Id.Contains('@')));
            bundle.GlobalTokens.AddRange(manifest.GlobalTokens);
            bundle.StandaloneControlTokens.AddRange(manifest.StandaloneControlTokens);

            foreach (var descriptor in manifest.ExtensionDescriptors)
            {
                if (descriptors.TryGetValue(descriptor.Namespace, out var previous))
                    Same(descriptor, previous.Definition, descriptor.Namespace, assembly.Name, previous.Assembly);
                else
                    descriptors.Add(descriptor.Namespace, (descriptor, assembly.Name));
            }
            foreach (var extension in manifest.Extensions)
            {
                if (!extensions.TryGetValue(extension.Namespace, out var fields))
                    extensions.Add(extension.Namespace, fields = new(StringComparer.Ordinal));
                foreach (var field in extension.Fields)
                {
                    if (fields.TryGetValue(field.Name, out var previous))
                        Same(field, previous.Field, $"{extension.Namespace}.{field.Name}", assembly.Name, previous.Assembly);
                    else
                        fields.Add(field.Name, (field, assembly.Name));
                }
            }
        }

        var dependencies = new List<DependencyBundle>();
        foreach (var resolution in product.Dependencies)
        {
            var link = resolution.Request;
            bundle.Dependencies.Add(link);
            if (resolution.Target is not { } target)
                continue;
            var document = resolution.InBatch ? completed[target.Product] : library.ReadBundle(target);
            if (!document.Assemblies.Any(a => string.Equals(a.PackageId, link.PackageId, StringComparison.OrdinalIgnoreCase)) ||
                config.Visibility == "public" && document.Product.Visibility != "public")
            {
                diagnostics.WriteLine($"warning: {config.Id}: '{target.Directory}' does not expose dependency package '{link.PackageId}'.");
                continue;
            }

            link.Product = target.Product;
            link.ProductVersion = target.Version.ToString();
            dependencies.Add(new DependencyBundle(link, document));
        }

        var referenced = References(bundle).SelectMany(Names).ToHashSet(StringComparer.Ordinal);
        referenced.UnionWith(externalTypes.Select(e => SinceCalculator.Bare(e.Enum.Id)));
        var localIds = bundle.Components.Select(c => c.Id).Concat(bundle.DataTypes.Select(t => t.Id)).Concat(bundle.Enums.Select(e => e.Id))
            .ToHashSet(StringComparer.Ordinal);
        var candidates = dependencies.SelectMany(d =>
                d.Document.Components.Select(c => (c.Id, c.Assembly)).Concat(d.Document.DataTypes.Select(t => (t.Id, t.Assembly)))
                    .Concat(d.Document.Enums.Select(e => (e.Id, e.Assembly))).Where(t => d.Owns(t.Assembly))
                    .Where(t => !localIds.Contains(t.Id) && (referenced.Contains(t.Id) || referenced.Contains(t.Id[2..])))
                    .Select(t => (t.Id, d.Document.Provenance.Product, d.Document.Provenance.Version, t.Assembly)))
            .Distinct().GroupBy(t => t.Id, StringComparer.Ordinal);
        foreach (var group in candidates)
        {
            var matches = group.ToArray();
            if (matches.Length == 1)
                bundle.ExternalTypes.Add(new ExternalTypeKnowledge { Id = group.Key, Product = matches[0].Product, ProductVersion = matches[0].Version });
            else
                diagnostics.WriteLine($"warning: {config.Id}: ambiguous external type '{group.Key}' in {string.Join(", ", matches.Select(m => $"{m.Product}/{m.Assembly}"))}.");
        }

        foreach (var group in externalTypes.GroupBy(t => t.Enum.Id, StringComparer.Ordinal))
        {
            // A referenced enum can be present in several consuming manifests. Preserve its compiler facts once.
            bundle.Enums.Add(group.OrderBy(e => e.Assembly, StringComparer.Ordinal).First().Enum);
        }

        bundle.ExtensionDescriptors = descriptors.Values.Select(d => d.Definition).ToList();
        bundle.Extensions = extensions.Select(e => new ExtensionEntryKnowledge { Namespace = e.Key, Fields = e.Value.Values.Select(v => v.Field).ToList() }).ToList();
        TokenSnapshotMerger.Apply(bundle, dependencies, options, repository.Products.Length == 1,
            bundle.Dependencies.Any(d => d.Product is null), diagnostics);
        SinceCalculator.Apply(bundle, baseline, bundle.ExternalTypes.Select(t => t.Id).ToHashSet(StringComparer.Ordinal));

        var narrativeRoot = Path.GetFullPath(config.NarrativeRoot, options.RepositoryRoot);
        TranslationMerger.Apply(bundle, input, narrativeRoot, diagnostics);
        if (config.Level != "L1")
            NarrativeMerge.Apply(bundle, config, dependencies, options.RepositoryRoot, narrativeRoot, baseline);

        var errors = BundleValidator.Validate(bundle);
        if (errors.Count != 0)
            throw new InvalidDataException(string.Join(Environment.NewLine, errors));
        return bundle;
    }

    private static IEnumerable<string> Names(string text) => Regex.Matches(text, @"(?:[A-Z]:)?[\w.]+").Select(m => m.Value);

    private static IEnumerable<string> References(BundleDocument bundle)
    {
        foreach (var c in bundle.Components)
        {
            foreach (var id in c.BaseTypes) yield return id;
            foreach (var p in c.Properties) { yield return p.Type; yield return p.DeclaredBy; }
            foreach (var e in c.Events) { yield return e.ArgsType; yield return e.DeclaredBy; }
            foreach (var m in c.Methods) { yield return m.Signature; yield return m.DeclaredBy; }
            foreach (var i in c.ItemData)
            {
                yield return i.DataType;
                foreach (var impl in i.Implementations) yield return impl;
            }
            foreach (var p in c.SemanticParts)
            {
                if (p.StyleType is { } style) yield return style;
                if (p.ContractType is { } contract) yield return contract;
            }
            foreach (var p in c.TemplateParts) yield return p.Type;
        }

        foreach (var t in bundle.DataTypes)
        {
            foreach (var id in t.Implements) yield return id;
            foreach (var p in t.Properties) { yield return p.Type; yield return p.DeclaredBy; }
        }
    }

    private static void Same<T>(T current, T previous, string key, string source, string otherSource)
    {
        if (JsonSerializer.Serialize(current) != JsonSerializer.Serialize(previous))
            throw new InvalidDataException($"Conflicting extension '{key}' in '{source}' and '{otherSource}'.");
    }

    private static LocalizedText Localize(JsonElement value, IEnumerable<string> languages)
    {
        var text = new LocalizedText();
        foreach (var language in languages)
        {
            if (value.TryGetProperty(language, out var entry) && entry.GetString() is { } content)
                text.Set(language, content);
        }
        return text;
    }

    private static string ToolVersion()
    {
        var assembly = typeof(BundleBuilder).Assembly;
        return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
            ?? assembly.GetName().Version!.ToString(3);
    }
}
