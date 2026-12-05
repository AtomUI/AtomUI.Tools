using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.Knowledge.Versioning;

namespace AtomUI.Tools.Agent.Docs.Input.Merge;

internal sealed record ProductInput(ProductConfig Config, ProductVersion Version,
    IReadOnlyList<KnowledgeDocument> Manifests, IReadOnlyList<BundleDependency> Dependencies);

internal sealed record ProductPartition(AgentConfig Config, IReadOnlyList<ProductInput> Selected, IReadOnlyDictionary<string, string> PackageOwners)
{
    public static ProductPartition Read(MergeOptions options, bool skipSelection = false)
    {
        var config = AgentConfigReader.Read(options.RepositoryRoot);
        var byAssembly = config.Products.SelectMany(product => product.Assemblies.Select(assembly => (assembly, product)))
            .ToDictionary(x => x.assembly, x => x.product, StringComparer.OrdinalIgnoreCase);
        var byName = new Dictionary<string, (KnowledgeDocument Document, string Path)>(StringComparer.OrdinalIgnoreCase);
        var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var directory = Path.Combine(options.WorkDirectory, "knowledge");
        if (!Directory.Exists(directory))
        {
            throw new InvalidDataException($"Knowledge manifests are missing at '{directory}'. Run extract first.");
        }

        foreach (var path in Directory.EnumerateFiles(directory, "*.knowledge.json").Order(StringComparer.Ordinal))
        {
            KnowledgeDocument document;
            try
            {
                document = KnowledgeJsonReader.Read(File.ReadAllText(path));
            }
            catch (Exception ex) when (ex is FormatException or InvalidDataException or System.Text.Json.JsonException)
            {
                throw new InvalidDataException($"Invalid knowledge manifest '{path}': {ex.Message}", ex);
            }
            var name = document.Assembly.Name;
            if (!byName.TryAdd(name, (document, path)))
            {
                throw new InvalidDataException($"Duplicate manifest for '{name}': '{byName[name].Path}' and '{path}'.");
            }

            if (config.IgnoredAssemblies.Contains(name))
            {
                continue;
            }

            if (!byAssembly.TryGetValue(name, out var owner))
            {
                throw new InvalidDataException($"Assembly '{name}' in '{path}' is not assigned to a product or ignored.");
            }

            if (document.Assembly.PackageId is { Length: > 0 } package)
            {
                if (owners.TryGetValue(package, out var existing) && existing != owner.Id)
                {
                    throw new InvalidDataException($"Package '{package}' has conflicting owners '{existing}' and '{owner.Id}'.");
                }

                owners[package] = owner.Id;
            }
        }

        var selection = options.Products.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unknown = selection.Except(config.Products.Select(p => p.Id), StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToArray();
        if (unknown.Length > 0)
        {
            throw new InvalidDataException($"Unknown products: {string.Join(", ", unknown)}.");
        }

        var expectedVersion = options.ProductVersion is { } specified ? ProductVersion.Parse(specified) : null;
        var selected = new List<ProductInput>();
        foreach (var product in config.Products.Where(p => !skipSelection && (selection.Count == 0 || selection.Contains(p.Id))).OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            var manifests = new List<KnowledgeDocument>();
            foreach (var assembly in product.Assemblies.Order(StringComparer.Ordinal))
            {
                if (!byName.TryGetValue(assembly, out var entry))
                {
                    throw new InvalidDataException($"Product '{product.Id}' is missing knowledge manifest for '{assembly}'.");
                }

                manifests.Add(entry.Document);
            }

            var first = manifests[0];
            if (!ProductVersion.TryParse(first.Assembly.Version, out var current))
            {
                throw new InvalidDataException($"Assembly '{first.Assembly.Name}' has invalid product version '{first.Assembly.Version}'.");
            }

            foreach (var document in manifests)
            {
                if (document.Assembly.Version != current.ToString() || document.Standard != config.Standard
                    || document.Extractor.Name != first.Extractor.Name || document.Extractor.Version != first.Extractor.Version)
                {
                    throw new InvalidDataException($"Manifest '{document.Assembly.Name}' differs from product '{product.Id}' in version, standard or extractor.");
                }
            }

            if (expectedVersion is not null && !expectedVersion.Equals(current))
            {
                throw new InvalidDataException($"Product '{product.Id}' has version '{current}', expected '{expectedVersion}'.");
            }

            var packages = manifests.Select(m => m.Assembly.PackageId).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (product.CarrierPackage is { } carrier && !packages.Contains(carrier))
            {
                throw new InvalidDataException($"Carrier package '{carrier}' does not belong to '{product.Id}'.");
            }

            var dependencies = new Dictionary<string, (string Version, string Source)>(StringComparer.OrdinalIgnoreCase);
            foreach (var manifest in manifests)
            {
                foreach (var dependency in manifest.Dependencies)
                {
                    if (dependencies.TryGetValue(dependency.PackageId, out var previous) && previous.Version != dependency.Version)
                    {
                        throw new InvalidDataException($"Product '{product.Id}' depends on conflicting '{dependency.PackageId}' versions: '{previous.Version}' from '{previous.Source}' and '{dependency.Version}' from '{manifest.Assembly.Name}'.");
                    }

                    dependencies[dependency.PackageId] = (dependency.Version, manifest.Assembly.Name);
                }
            }

            selected.Add(new ProductInput(product, current, manifests, dependencies
                .Where(d => !packages.Contains(d.Key)).OrderBy(d => d.Key, StringComparer.Ordinal)
                .Select(d => new BundleDependency { PackageId = d.Key, Version = d.Value.Version }).ToArray()));
        }

        return new ProductPartition(config, selected, owners);
    }
}
