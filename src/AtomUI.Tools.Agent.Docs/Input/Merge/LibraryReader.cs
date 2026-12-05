using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.Knowledge.Versioning;

namespace AtomUI.Tools.Agent.Docs.Input.Merge;

internal sealed record LibraryVersion(string Product, ProductVersion Version)
{
    public string Directory => $"{Product}/{Version}";
    public string Manifest => $"{Directory}/manifest.json";
    public string Bundle => $"{Directory}/bundle.json";
}

internal sealed record LibraryProduct(LibraryVersion? Latest, LibraryVersion[] Versions);

internal sealed class LibraryReader(string? root)
{
    private readonly SortedDictionary<string, byte[]> _catalog = new(StringComparer.Ordinal);
    private readonly Dictionary<LibraryVersion, BundleDocument> _bundles = [];
    public Dictionary<string, LibraryProduct> Products { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> PackageOwners { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static LibraryReader Open(string? root)
    {
        var reader = new LibraryReader(root);
        if (root is null)
        {
            return reader;
        }

        const string rootManifest = "manifest.json";
        using var library = reader.ReadManifest(rootManifest, catalog: true);
        foreach (var item in Field(library.RootElement, "products", rootManifest).EnumerateArray())
        {
            var id = String(item, "id", rootManifest);
            if (!char.IsAsciiLetterOrDigit(id[0]) || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-'))
            {
                throw new InvalidDataException($"Invalid product directory '{id}' in '{rootManifest}'.");
            }

            var manifestPath = $"{id}/manifest.json";
            Expect(item, "manifest", manifestPath, rootManifest);
            using var manifest = reader.ReadManifest(manifestPath, catalog: true);
            Expect(manifest.RootElement, "product", id, manifestPath);
            var versions = new HashSet<LibraryVersion>();
            foreach (var entry in Field(manifest.RootElement, "versions", manifestPath).EnumerateArray())
            {
                var version = new LibraryVersion(id, ProductVersion.Parse(String(entry, "version", manifestPath)));
                Expect(entry, "manifest", $"{version.Version}/manifest.json", manifestPath);
                if (Field(entry, "prerelease", manifestPath).GetBoolean() != version.Version.IsPrerelease || !versions.Add(version))
                {
                    throw new InvalidDataException($"Invalid or repeated version '{version.Directory}' in '{manifestPath}'.");
                }
            }

            var ordered = versions.OrderByDescending(v => v.Version).ToArray();
            var latest = ordered.FirstOrDefault(v => !v.Version.IsPrerelease) ?? ordered.FirstOrDefault();
            if (OptionalString(manifest.RootElement, "latest") != latest?.Version.ToString() ||
                OptionalString(item, "latest") != latest?.Version.ToString() ||
                reader.Products.Keys.Contains(id, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Inconsistent latest or duplicate product '{id}' in '{manifestPath}'.");
            }

            reader.Products.Add(id, new LibraryProduct(latest, ordered));
            foreach (var package in Field(item, "packages", rootManifest).EnumerateArray())
            {
                var packageId = package.GetString();
                if (string.IsNullOrWhiteSpace(packageId) || !reader.PackageOwners.TryAdd(packageId, id))
                {
                    throw new InvalidDataException($"Invalid or conflicting ownership of package '{packageId}' at '{id}'.");
                }
            }
        }

        return reader;
    }

    public string Fingerprint()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (path, bytes) in _catalog)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(path + "\0"));
            hash.AppendData(SHA256.HashData(bytes));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    public void VerifyCatalog()
    {
        foreach (var (path, bytes) in _catalog)
        {
            if (!ReadBytes(path).AsSpan().SequenceEqual(bytes))
            {
                throw new InvalidDataException($"Library catalog changed at '{path}'. Run plan again against a fixed snapshot.");
            }
        }
    }

    public BundleDocument ReadBundle(LibraryVersion version)
    {
        if (_bundles.TryGetValue(version, out var cached))
        {
            return cached;
        }

        using var manifest = ReadManifest(version.Manifest, catalog: false);
        Expect(manifest.RootElement, "product", version.Product, version.Manifest);
        Expect(manifest.RootElement, "version", version.Version.ToString(), version.Manifest);
        var artifact = Field(manifest.RootElement, "bundle", version.Manifest);
        Expect(artifact, "path", "bundle.json", version.Manifest);

        var text = new UTF8Encoding(false, true).GetString(ReadBytes(version.Bundle));
        var normalized = Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'));
        var hash = Convert.ToHexStringLower(SHA256.HashData(normalized));
        if (Field(artifact, "bytes", version.Manifest).GetInt64() != normalized.LongLength ||
            String(artifact, "sha256", version.Manifest) != hash)
        {
            throw new InvalidDataException($"Byte count or SHA-256 mismatch for '{version.Bundle}'.");
        }

        try
        {
            var bundle = BundleJsonReader.Read(text);
            if (bundle.Product.Id != version.Product || bundle.Provenance.Version != version.Version.ToString())
            {
                throw new InvalidDataException("Bundle provenance does not match the library version.");
            }

            var errors = BundleValidator.Validate(bundle);
            if (errors.Count > 0)
            {
                throw new InvalidDataException(string.Join(Environment.NewLine, errors));
            }

            _bundles.Add(version, bundle);
            return bundle;
        }
        catch (Exception ex) when (ex is FormatException or InvalidDataException or JsonException or NotSupportedException)
        {
            throw new InvalidDataException($"Invalid library bundle '{version.Bundle}': {ex.Message}", ex);
        }
    }

    private JsonDocument ReadManifest(string path, bool catalog)
    {
        var bytes = ReadBytes(path);
        try
        {
            var document = JsonDocument.Parse(bytes);
            if (document.RootElement.TryGetProperty("schemaVersion", out var schema) &&
                schema.ValueKind == JsonValueKind.Number && schema.TryGetInt32(out var version) && version == 1)
            {
                if (catalog)
                {
                    _catalog.Add(path, bytes);
                }

                return document;
            }

            document.Dispose();
            throw new InvalidDataException($"Unsupported schemaVersion in '{path}'.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid manifest '{path}': {ex.Message}", ex);
        }
    }

    private byte[] ReadBytes(string path)
    {
        var cursor = root ?? throw new InvalidOperationException("A library root is required.");
        var parts = path.Split('/');
        for (var i = 0; i < parts.Length; i++)
        {
            cursor = Path.Combine(cursor, parts[i]);
            FileSystemInfo entry = i == parts.Length - 1 ? new FileInfo(cursor) : new DirectoryInfo(cursor);
            if (entry.LinkTarget is not null)
            {
                throw new InvalidDataException($"Library artifact '{path}' traverses linked path '{cursor}'.");
            }

            if (!entry.Exists)
            {
                throw new InvalidDataException($"Required library file '{path}' is missing. Check out the advertised path and retry.");
            }
        }

        return File.ReadAllBytes(cursor);
    }

    private static JsonElement Field(JsonElement element, string name, string path) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value :
            throw new InvalidDataException($"Required field '{name}' is missing in '{path}'.");

    private static string String(JsonElement element, string name, string path) =>
        Field(element, name, path) is { ValueKind: JsonValueKind.String } value && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()! : throw new InvalidDataException($"Invalid '{name}' in '{path}'.");

    private static string? OptionalString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() : null;

    private static void Expect(JsonElement element, string name, string expected, string path)
    {
        if (String(element, name, path) != expected)
        {
            throw new InvalidDataException($"Expected '{name}' to be '{expected}' in '{path}'.");
        }
    }
}
