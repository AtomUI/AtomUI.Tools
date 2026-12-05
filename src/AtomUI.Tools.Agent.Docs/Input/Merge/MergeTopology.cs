using System.Text.Json;
using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.Knowledge.Versioning;

namespace AtomUI.Tools.Agent.Docs.Input.Merge;

internal sealed record ResolvedDependency(BundleDependency Request, LibraryVersion? Target, bool InBatch);
internal sealed record MergeProduct(ProductInput Input, LibraryVersion? Latest, LibraryVersion? SinceBase,
    ResolvedDependency[] Dependencies);

internal sealed record MergePlan(string[] ReadPaths, string[] WriteDirectories, string ManifestFingerprint)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions) + "\n";

    public void Verify(string path)
    {
        var saved = JsonSerializer.Deserialize<MergePlan>(File.ReadAllText(path), JsonOptions);
        if (saved?.ReadPaths is null || saved.WriteDirectories is null ||
            saved.ManifestFingerprint != ManifestFingerprint || !saved.ReadPaths.SequenceEqual(ReadPaths) ||
            !saved.WriteDirectories.SequenceEqual(WriteDirectories))
        {
            throw new InvalidDataException($"Library catalog or bundle selection differs from '{path}'. Run plan again.");
        }
    }
}

internal sealed record MergeTopology(MergeProduct[] Products, MergePlan Plan)
{
    public static MergeTopology Create(ProductPartition partition, LibraryReader library, TextWriter diagnostics)
    {
        var owners = new Dictionary<string, string>(library.PackageOwners, StringComparer.OrdinalIgnoreCase);
        foreach (var (package, product) in partition.PackageOwners)
        {
            if (owners.TryGetValue(package, out var existing) && existing != product)
            {
                throw new InvalidDataException($"Package '{package}' has conflicting owners '{existing}' and '{product}'.");
            }

            owners[package] = product;
        }

        var selected = partition.Selected.ToDictionary(p => p.Config.Id, StringComparer.Ordinal);
        var ordered = new List<MergeProduct>();
        var visiting = new List<string>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var paths = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var product in partition.Selected)
        {
            Visit(product);
        }

        return new MergeTopology(ordered.ToArray(), new MergePlan(paths.ToArray(),
            selected.Values.Select(p => $"{p.Config.Id}/{p.Version}/").Order(StringComparer.Ordinal).ToArray(), library.Fingerprint()));

        void Visit(ProductInput product)
        {
            var id = product.Config.Id;
            if (visited.Contains(id))
            {
                return;
            }

            var cycleStart = visiting.IndexOf(id);
            if (cycleStart >= 0)
            {
                throw new InvalidDataException($"Cross-product dependency cycle: {string.Join(" -> ", visiting.Skip(cycleStart).Append(id))}.");
            }

            visiting.Add(id);
            foreach (var owner in product.Dependencies.Select(d => owners.GetValueOrDefault(d.PackageId)).OfType<string>()
                         .Where(selected.ContainsKey).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            {
                Visit(selected[owner]);
            }

            var latest = library.Products.GetValueOrDefault(id)?.Latest;
            var baseline = library.Products.GetValueOrDefault(id)?.Versions
                .FirstOrDefault(v => !v.Version.IsPrerelease && v.Version.CompareTo(product.Version) < 0);
            Add(latest);
            Add(baseline);
            var dependencies = product.Dependencies.Select(request =>
            {
                var owner = owners.GetValueOrDefault(request.PackageId);
                var wanted = ProductVersion.Parse(request.Version);
                var candidates = owner is null ? Array.Empty<LibraryVersion>() :
                    library.Products.GetValueOrDefault(owner)?.Versions ?? [];
                var inBatch = owner is not null && selected.TryGetValue(owner, out var local) &&
                    local.Manifests.Any(m => string.Equals(m.Assembly.PackageId, request.PackageId, StringComparison.OrdinalIgnoreCase))
                    ? new LibraryVersion(owner, local.Version) : null;
                var target = candidates.Concat(inBatch is null ? [] : [inBatch])
                    .Where(c => c.Version.Equals(wanted) || (!c.Version.IsPrerelease &&
                        c.Version.Major == wanted.Major && c.Version.Minor == wanted.Minor && c.Version.CompareTo(wanted) <= 0))
                    .OrderByDescending(c => c.Version).FirstOrDefault();
                var useInBatch = target is not null && target.Equals(inBatch);
                if (target is null)
                {
                    diagnostics.WriteLine($"warning: {id}: no matching knowledge version for dependency '{request.PackageId}' {request.Version}.");
                }
                else if (!useInBatch)
                {
                    Add(target);
                }

                return new ResolvedDependency(request, target, useInBatch);
            }).ToArray();

            visiting.RemoveAt(visiting.Count - 1);
            visited.Add(id);
            ordered.Add(new MergeProduct(product, latest, baseline, dependencies));
        }

        void Add(LibraryVersion? version)
        {
            if (version is not null)
            {
                paths.Add(version.Manifest);
                paths.Add(version.Bundle);
            }
        }
    }
}
