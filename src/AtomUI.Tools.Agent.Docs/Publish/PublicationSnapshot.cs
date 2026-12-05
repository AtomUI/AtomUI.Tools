using System.Text.RegularExpressions;
using AtomUI.Tools.Agent.Docs.Input.Merge;
using AtomUI.Tools.Agent.Docs.Render;
using AtomUI.Tools.Agent.Docs.Verification;
using AtomUI.Tools.Agent.Knowledge.Versioning;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace AtomUI.Tools.Agent.Docs.Publish;

internal enum PublishMode { New, Rerender, Force, Verify }

internal sealed class PublicationSnapshot
{
    private readonly Dictionary<string, byte[]> _read = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ProductEntry> _products;
    private readonly Dictionary<LibraryVersion, VersionManifest> _versions = [];
    private readonly bool _sparse;

    public string Root { get; }
    public LibraryReader Library { get; }

    public PublicationSnapshot(string root, bool sparse)
    {
        Root = PublicationPath.PhysicalDirectory(root);
        _sparse = sparse;
        var catalog = PublicationPath.CheckedPath(Root, "manifest.json");
        if (File.Exists(catalog))
        {
            Library = LibraryReader.Open(Root);
            _products = LibraryJson.Read<RootManifest>(Read("manifest.json"), "manifest.json").Products
                .ToDictionary(p => p.Id, StringComparer.Ordinal);
        }
        else
        {
            if (Directory.Exists(Root) && Directory.EnumerateDirectories(Root)
                .Any(d => !Path.GetFileName(d).StartsWith('.') && File.Exists(Path.Combine(d, "manifest.json"))))
                throw new InvalidDataException("The existing library has product manifests but no root manifest.json.");
            Library = LibraryReader.Open(null);
            _products = new Dictionary<string, ProductEntry>(StringComparer.Ordinal);
        }
    }

    public byte[] Read(string relative)
    {
        if (_read.TryGetValue(relative, out var bytes))
            return bytes;
        var path = PublicationPath.CheckedPath(Root, relative);
        if (!File.Exists(path))
            throw new InvalidDataException($"Required library file '{relative}' is missing. Check out the advertised path.");
        bytes = File.ReadAllBytes(path);
        _read.Add(relative, bytes);
        return bytes;
    }

    public VersionManifest Version(LibraryVersion entry)
    {
        if (_versions.TryGetValue(entry, out var cached))
            return cached;
        var version = LibraryJson.Read<VersionManifest>(Read(entry.Manifest), entry.Manifest);
        if (version.Product != entry.Product || version.Version != entry.Version.ToString() || version.Bundle?.Path != "bundle.json" ||
            version.Languages is not { Length: > 0 } || version.DefaultLanguage != version.Languages[0] ||
            version.Indexes is null || version.Aggregates is null || version.Controls is null ||
            version.Services is null || version.Pages is null)
            throw new InvalidDataException($"Invalid version identity or files in '{entry.Manifest}'.");

        foreach (var artifact in version.Artifacts())
            PublicationPath.RequireRelative(artifact.Path);
        if (version.Indexes.Any(i => i.Path != IndexRenderer.IndexPath(i.Language, version.DefaultLanguage)) ||
            !version.Indexes.Select(i => i.Language).SequenceEqual(version.Languages) ||
            version.Artifacts().GroupBy(a => a.Path, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new InvalidDataException($"Inconsistent language indexes or duplicate paths in '{entry.Manifest}'.");
        _versions.Add(entry, version);
        return version;
    }

    public void VerifySnapshot()
    {
        Library.VerifyCatalog();
        foreach (var (path, bytes) in _read)
        {
            var physical = PublicationPath.CheckedPath(Root, path);
            if (!File.Exists(physical) || !File.ReadAllBytes(physical).AsSpan().SequenceEqual(bytes))
                throw new InvalidDataException($"Library changed at '{path}'. Rebuild the publication plan.");
        }
        if (!_read.ContainsKey("manifest.json") && File.Exists(PublicationPath.CheckedPath(Root, "manifest.json")))
            throw new InvalidDataException("The library catalog now exists. Rebuild the publication plan.");
    }

    public string[] RequiredPaths(IEnumerable<string> products)
    {
        var selected = products.ToHashSet(StringComparer.Ordinal);
        var paths = new SortedSet<string>(_products.Keys.Where(p => !selected.Contains(p)).Select(p => $"{p}/llms.txt"), StringComparer.Ordinal);
        foreach (var product in selected.Order(StringComparer.Ordinal))
        {
            foreach (var entry in Library.Products.GetValueOrDefault(product)?.Versions ?? [])
            {
                paths.Add(entry.Manifest);
                foreach (var artifact in Version(entry).Artifacts().Where(a => a.Path != "bundle.json"))
                    paths.Add($"{entry.Directory}/{artifact.Path}");
            }
        }
        return paths.ToArray();
    }

    public PublicationCandidate Prepare(IReadOnlyList<RenderedVersion> versions, PublishMode mode)
    {
        if (versions.Count == 0)
            throw new InvalidDataException("No products to publish.");
        var targets = versions.ToDictionary(v => v.Product, StringComparer.OrdinalIgnoreCase);
        var outputs = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var stale = new SortedSet<string>(StringComparer.Ordinal);
        var manifestProducts = new Dictionary<string, ProductEntry>(_products, StringComparer.Ordinal);
        var plannedVersions = new List<string>();
        foreach (var candidate in versions)
        {
            var product = candidate.Product;
            var dirs = PublishedVersions(product);
            var alreadyPublished = dirs.Any(v => v.Version.Equals(candidate.Version));
            var physical = PublicationPath.CheckedPath(Root, candidate.Directory);
            if (mode == PublishMode.New && (alreadyPublished || Directory.Exists(physical) || File.Exists(physical)))
                throw new InvalidDataException($"Version {candidate.Version} already published or target directory exists at '{candidate.Directory}'.");
            if (mode != PublishMode.New && !alreadyPublished)
                throw new InvalidDataException($"Published version '{candidate.Directory}' does not exist.");

            var prior = mode == PublishMode.New ? null : Version(new LibraryVersion(product, candidate.Version));
            if (mode == PublishMode.Rerender && prior!.Bundle != candidate.Manifest.Bundle)
                throw new InvalidDataException($"Re-render would change the bundle manifest for '{candidate.Directory}'.");

            foreach (var (path, bytes) in candidate.Files)
                outputs.Add($"{candidate.Directory}/{path}", bytes);

            if (mode != PublishMode.New)
            {
                foreach (var path in EnumerateVersionFiles(candidate.Directory)
                             .Where(p => PublicationPath.VersionFile(p) && !candidate.Files.ContainsKey(p)))
                    stale.Add($"{candidate.Directory}/{path}");
            }

            var all = dirs.Select(v => v.Version).Append(candidate.Version).Distinct().OrderDescending().ToArray();
            var latest = PublicationVersions.SelectLatest(all)!;
            var oldLatest = new LibraryVersion(product, latest);
            var latestManifest = latest.Equals(candidate.Version) ? candidate.Manifest : Version(oldLatest);
            foreach (var index in latestManifest.Indexes)
            {
                var content = latest.Equals(candidate.Version) ? candidate.Files[index.Path] :
                    ReadArtifact(oldLatest, new Artifact(index.Path, index.Bytes, index.Sha256));
                var entry = IndexRenderer.IndexPath(index.Language, latestManifest.DefaultLanguage);
                outputs.Add($"{product}/{entry}", LibraryJson.Encode(IndexRenderer.ProductIndex(latestManifest.DisplayName,
                    index.Language, latest, LibraryJson.ReadText(LibraryJson.Normalize(content)), all)));
            }

            var productDirectory = PublicationPath.CheckedPath(Root, product);
            if (Directory.Exists(productDirectory))
            {
                foreach (var path in Directory.EnumerateFiles(productDirectory).Select(Path.GetFileName)
                    .OfType<string>().Where(LLMsTxtStructure.IsIndexFile))
                {
                    if (!outputs.ContainsKey($"{product}/{path}"))
                        stale.Add($"{product}/{path}");
                }
            }
            outputs.Add($"{product}/manifest.json", LibraryJson.Write(new ProductManifest(1, product, latest.ToString(),
                all.Select(v => new VersionEntry(v.ToString(), v.IsPrerelease, $"{v}/manifest.json")).ToArray())));
            manifestProducts[product] = latest.Equals(candidate.Version) ? candidate.Describe() :
                _products.TryGetValue(product, out var description) && description.Latest == latest.ToString()
                    ? description : throw new InvalidDataException($"Missing latest metadata for '{product}/{latest}'.");
            plannedVersions.Add(candidate.Directory);
        }

        var rootEntries = manifestProducts.Values.OrderBy(p => p.Id, StringComparer.Ordinal).ToArray();
        ValidateRootOwnership(rootEntries, targets);
        outputs.Add("manifest.json", LibraryJson.Write(new RootManifest(1, rootEntries)));
        outputs.Add("llms.txt", LibraryJson.Encode(IndexRenderer.RootIndex(rootEntries.Select(p =>
            (p.Id, p.DisplayName, p.Description.TryGet(p.DefaultLanguage, out var description) ? description : "")))));
        var historical = versions.SelectMany(candidate => PublishedVersions(candidate.Product)
            .Where(old => !old.Version.Equals(candidate.Version))).ToArray();
        foreach (var entry in historical)
        {
            var version = Version(entry);
            foreach (var artifact in version.Artifacts().Where(a => a.Path != "bundle.json"))
            {
                var bytes = ReadArtifact(entry, artifact);
                if (LLMsTxtStructure.IsIndexFile(artifact.Path))
                    ValidateIndex($"{entry.Directory}/{artifact.Path}", bytes, outputs, readHistoricalLinks: true);
            }
        }
        foreach (var (path, bytes) in outputs.Where(x => LLMsTxtStructure.IsIndexFile(x.Key)))
            ValidateIndex(path, bytes, outputs, readHistoricalLinks: false);
        foreach (var (path, bytes) in outputs.Where(x => x.Key.EndsWith(".md", StringComparison.Ordinal) ||
                                                       x.Key.EndsWith(".txt", StringComparison.Ordinal)))
        {
            var content = LibraryJson.ReadText(bytes);
            if (!content.Contains(DocumentPages.Marker("cn"), StringComparison.Ordinal) && !content.Contains(DocumentPages.Marker("en"), StringComparison.Ordinal))
                throw new InvalidDataException($"'{path}' is missing the generated marker.");
            if (Regex.IsMatch(content, @"\b(?:TODO|TBD)\b", RegexOptions.CultureInvariant))
                throw new InvalidDataException($"'{path}' has a forbidden placeholder.");
        }

        return new PublicationCandidate(outputs, stale.ToArray(), plannedVersions.ToArray());
    }

    public void Verify(PublicationCandidate candidate)
    {
        foreach (var (path, expected) in candidate.Files)
        {
            if (!LibraryJson.Normalize(Read(path)).AsSpan().SequenceEqual(LibraryJson.Normalize(expected)))
                throw new InvalidDataException($"Stale generated file '{path}'.");
        }
        if (candidate.Stale.FirstOrDefault() is { } stale)
            throw new InvalidDataException($"Stale generated file '{stale}'.");
        VerifySnapshot();
    }

    private LibraryVersion[] PublishedVersions(string product)
    {
        if (Library.Products.Keys.Any(id => id != product && id.Equals(product, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException($"Product '{product}' conflicts with a published ID.");
        var known = Library.Products.GetValueOrDefault(product)?.Versions ?? [];
        foreach (var version in known)
            Version(version);
        if (!_sparse && Directory.Exists(Path.Combine(Root, product)))
        {
            var discovered = Directory.EnumerateDirectories(PublicationPath.CheckedPath(Root, product))
                .Select(Path.GetFileName).Where(name => ProductVersion.TryParse(name, out _) &&
                    File.Exists(PublicationPath.CheckedPath(Root, $"{product}/{name}/manifest.json"))).OfType<string>();
            if (!discovered.ToHashSet(StringComparer.Ordinal).SetEquals(known.Select(v => v.Version.ToString())))
                throw new InvalidDataException($"Published directories for '{product}' disagree with its product manifest.");
        }
        return known;
    }

    private IEnumerable<string> EnumerateVersionFiles(string directory)
    {
        var path = PublicationPath.CheckedPath(Root, directory);
        var pending = new Stack<string>();
        pending.Push(path);
        while (pending.TryPop(out var current))
        {
            foreach (var entry in new DirectoryInfo(current).EnumerateFileSystemInfos())
            {
                var relative = Path.GetRelativePath(path, entry.FullName).Replace(Path.DirectorySeparatorChar, '/');
                if (entry.LinkTarget is not null)
                {
                    if (PublicationPath.VersionFile(relative) || relative is "controls" or "services" or "guides")
                        throw new InvalidDataException($"Unsafe symbolic link '{directory}/{relative}'.");
                    continue;
                }
                if (entry is DirectoryInfo)
                {
                    if (relative is "controls" or "services" or "guides" || PublicationPath.VersionFile(relative))
                        pending.Push(entry.FullName);
                    continue;
                }
                yield return relative;
            }
        }
    }

    private byte[] ReadArtifact(LibraryVersion version, Artifact artifact)
    {
        var relative = $"{version.Directory}/{artifact.Path}";
        var bytes = Read(relative);
        var actual = LibraryJson.Hash(artifact.Path, bytes);
        if (actual.Bytes != artifact.Bytes || actual.Sha256 != artifact.Sha256)
            throw new InvalidDataException($"Hash or size mismatch for '{relative}'.");
        return bytes;
    }

    private void ValidateIndex(string path, byte[] bytes, IReadOnlyDictionary<string, byte[]> candidate, bool readHistoricalLinks)
    {
        var content = LibraryJson.ReadText(bytes);
        var diagnostics = LLMsTxtStructure.Validate(path, content);
        if (diagnostics.Count > 0)
            throw new InvalidDataException(string.Join(Environment.NewLine, diagnostics));
        if (!content.Contains(DocumentPages.Marker("cn"), StringComparison.Ordinal) &&
            !content.Contains(DocumentPages.Marker("en"), StringComparison.Ordinal))
            throw new InvalidDataException($"'{path}' lacks a generated marker.");

        var prefix = path.Contains('/') ? path[..(path.LastIndexOf('/') + 1)] : "";
        foreach (var link in Markdown.Parse(content).Descendants<LinkInline>())
        {
            if (link.Url is not { Length: > 0 } url)
                throw new InvalidDataException($"Empty link in '{path}'.");
            if (Uri.TryCreate(url, UriKind.Absolute, out var external) && external.Scheme is "http" or "https" && !string.IsNullOrEmpty(external.Host))
                continue;
            if (!url.StartsWith("./", StringComparison.Ordinal))
                throw new InvalidDataException($"Link '{url}' leaves '{path}' boundary.");
            var relative = prefix + Uri.UnescapeDataString(url[2..].Split('#')[0]);
            var file = PublicationPath.CheckedPath(Root, relative);
            if (candidate.ContainsKey(relative))
                continue;
            if (!File.Exists(file))
                throw new InvalidDataException($"Link '{url}' in '{path}' targets missing '{relative}'.");
            if (readHistoricalLinks)
                Read(relative);
        }
    }

    private static void ValidateRootOwnership(ProductEntry[] products, Dictionary<string, RenderedVersion> candidates)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var packages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var product in products)
        {
            if (!names.Add(product.Id))
                throw new InvalidDataException($"Conflicting product ID '{product.Id}'.");
            foreach (var alias in product.Aliases ?? [])
            {
                if (!names.Add(alias))
                    throw new InvalidDataException($"Conflicting product alias '{alias}'.");
            }
            foreach (var package in product.Packages.Concat(candidates.GetValueOrDefault(product.Id)?.Manifest.Packages ?? []).Distinct(StringComparer.OrdinalIgnoreCase))
                if (!packages.TryAdd(package, product.Id))
                    throw new InvalidDataException($"Package '{package}' is claimed by '{packages[package]}' and '{product.Id}'.");
        }
    }
}

internal sealed record PublicationCandidate(IReadOnlyDictionary<string, byte[]> Files, string[] Stale, string[] Versions);
