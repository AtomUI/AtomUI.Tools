using System.Globalization;
using System.Text;
using System.Text.Json;
using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Localization;
using AtomUI.Tools.LLMsGenerator.Markdown;
using AtomUI.Tools.LLMsGenerator.Versioning;

namespace AtomUI.Tools.LLMsGenerator.Writers;

/// <summary>
/// Rebuilds the product entries, the product-level manifest, the library-root llms.txt and the library-level
/// manifest from what is on disk (see docs/reference/llms/repository-layout.md and manifest-schema.md).
/// </summary>
public static class LLMsLibraryIndexWriter
{
    private const string LibraryTitle = "AtomUI LLMS";

    private const string LibraryDescription = "AtomUI 生态各产品面向 LLM 的文档索引。";

    private const string LibraryLanguage = "cn";

    private const string ProductsSectionTitle = "Products";

    private const string OptionalSectionTitle = "Optional";

    /// <summary>
    /// Product entries (one per language of the latest version) and the product-level manifest. Only reads
    /// <c>&lt;P&gt;/&lt;SemVer&gt;/manifest.json</c> and the latest version's indexes; returns nothing when the
    /// product has no version.
    /// </summary>
    public static IReadOnlyList<GeneratedLLMsFile> BuildProductFiles(string libraryRoot, string productId)
    {
        var versions = FindVersions(libraryRoot, productId);
        var latest = VersionSelector.SelectLatest(versions);
        if (latest is null)
        {
            return [];
        }

        var latestManifest = VersionManifestInfo.Read(libraryRoot, productId, latest);
        var history = VersionSelector.SelectHistory(versions, latest);
        var files = latestManifest.Languages
                                  .Select(language => new GeneratedLLMsFile(
                                      LLMsPaths.ProductEntry(productId, language, latestManifest.DefaultLanguage),
                                      BuildProductEntry(libraryRoot, productId, latest, history, latestManifest, language)))
                                  .ToList();
        files.Add(new GeneratedLLMsFile(
            LLMsPaths.ProductManifest(productId),
            BuildProductManifest(productId, latest, versions)));
        return files;
    }

    /// <summary>
    /// The library-root llms.txt and the library-level manifest. Only reads the product-level manifests of the
    /// directories under <paramref name="libraryRoot"/> and the version-level manifest of each product's latest.
    /// </summary>
    public static IReadOnlyList<GeneratedLLMsFile> BuildRootFiles(string libraryRoot)
    {
        var products = FindProducts(libraryRoot);
        return
        [
            new GeneratedLLMsFile(LLMsPaths.RootIndex, BuildRootIndex(products)),
            new GeneratedLLMsFile(LLMsPaths.RootManifest, BuildRootManifest(products))
        ];
    }

    public static void Write(string libraryRoot, IReadOnlyList<GeneratedLLMsFile> files)
    {
        foreach (var file in files)
        {
            var path = Path.Combine(libraryRoot, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file.Content);
        }
    }

    private static IReadOnlyList<ProductVersion> FindVersions(string libraryRoot, string productId)
    {
        var productDirectory = Path.Combine(libraryRoot, productId);
        if (!Directory.Exists(productDirectory))
        {
            return [];
        }

        return Directory.GetDirectories(productDirectory)
                        .Select(Path.GetFileName)
                        .Where(name => GeneratedPathRules.IsPublishedVersion(libraryRoot, productId, name))
                        .Select(name => ProductVersion.Parse(name!))
                        .ToArray();
    }

    private static string BuildProductEntry(
        string libraryRoot,
        string productId,
        ProductVersion latest,
        IReadOnlyList<ProductVersion> history,
        VersionManifestInfo latestManifest,
        string language)
    {
        var copy = LLMsLanguages.Get(language);
        var latestText = latest.ToString();
        var defaultLanguage = latestManifest.DefaultLanguage;
        var indexPath = LLMsPaths.VersionIndex(productId, latestText, language, defaultLanguage);
        var index = File.ReadAllText(Path.Combine(libraryRoot, indexPath)).ReplaceLineEndings("\n");
        var lines = index.TrimEnd('\n').Split('\n');

        var expectedTitle = $"# {latestManifest.DisplayName} {latestText}";
        if (!string.Equals(lines[0], expectedTitle, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{indexPath} does not start with '{expectedTitle}'.");
        }

        var versionPrefix = LLMsPaths.Relative(productId, LLMsPaths.VersionRoot(productId, latestText)) + "/";
        var otherLanguagesPrefix = copy.OtherLanguagesLabel + copy.LabelSeparator;
        var builder = new StringBuilder();
        builder.AppendLine($"# {latestManifest.DisplayName}");
        var hasOptional = false;
        var hasMarker = false;
        foreach (var line in lines.Skip(1))
        {
            if (string.Equals(line, copy.GeneratedMarker, StringComparison.Ordinal))
            {
                hasMarker = true;
                builder.AppendLine(line);
                builder.AppendLine();
                builder.AppendLine(string.Format(CultureInfo.InvariantCulture, copy.CurrentVersionFormat, latestText));
            }
            else if (line.StartsWith(otherLanguagesPrefix, StringComparison.Ordinal))
            {
                builder.AppendLine(RewriteLanguageLinks(line, productId, latestText, latestManifest));
            }
            else
            {
                hasOptional |= string.Equals(line, $"## {OptionalSectionTitle}", StringComparison.Ordinal);
                builder.AppendLine(line.Replace("](./", "](" + versionPrefix, StringComparison.Ordinal));
            }
        }

        if (!hasMarker)
        {
            throw new InvalidOperationException($"{indexPath} lacks the generated marker paragraph.");
        }

        if (history.Count > 0 && !hasOptional)
        {
            builder.AppendLine();
            builder.AppendLine($"## {OptionalSectionTitle}");
            builder.AppendLine();
        }

        foreach (var version in history)
        {
            var text = GeneratedMarkdown.EscapeLinkText($"{latestManifest.DisplayName} {version}");
            var path = LLMsPaths.VersionIndex(productId, version.ToString(), defaultLanguage, defaultLanguage);
            builder.AppendLine($"- [{text}]({LLMsPaths.Relative(productId, path)})");
        }

        return builder.ToString().ReplaceLineEndings("\n").TrimEnd() + "\n";
    }

    /// <summary>Links to the other version indexes become links to the sibling product entries.</summary>
    private static string RewriteLanguageLinks(
        string line,
        string productId,
        string latest,
        VersionManifestInfo latestManifest)
    {
        var versionRoot = LLMsPaths.VersionRoot(productId, latest);
        foreach (var language in latestManifest.Languages)
        {
            var versionIndex = LLMsPaths.VersionIndex(productId, latest, language, latestManifest.DefaultLanguage);
            var productEntry = LLMsPaths.ProductEntry(productId, language, latestManifest.DefaultLanguage);
            line = line.Replace(
                $"]({LLMsPaths.Relative(versionRoot, versionIndex)})",
                $"]({LLMsPaths.Relative(productId, productEntry)})",
                StringComparison.Ordinal);
        }

        return line;
    }

    private static string BuildProductManifest(
        string productId,
        ProductVersion latest,
        IReadOnlyList<ProductVersion> versions)
    {
        return WriteJson(writer =>
        {
            writer.WriteNumber("schemaVersion", LLMsManifestWriter.SchemaVersion);
            writer.WriteString("product", productId);
            writer.WriteString("latest", latest.ToString());
            writer.WriteStartArray("versions");
            foreach (var version in versions.OrderDescending())
            {
                writer.WriteStartObject();
                writer.WriteString("version", version.ToString());
                writer.WriteBoolean("prerelease", version.IsPrerelease);
                writer.WriteString(
                    "manifest",
                    ManifestRelative(productId, LLMsPaths.VersionManifest(productId, version.ToString())));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        });
    }

    private static IReadOnlyList<ProductInfo> FindProducts(string libraryRoot)
    {
        if (!Directory.Exists(libraryRoot))
        {
            return [];
        }

        return Directory.GetDirectories(libraryRoot)
                        .Select(Path.GetFileName)
                        .OfType<string>()
                        .Where(name => name.Length > 0 &&
                                       File.Exists(Path.Combine(libraryRoot, LLMsPaths.ProductManifest(name))))
                        .Order(StringComparer.Ordinal)
                        .Select(productId => ReadProduct(libraryRoot, productId))
                        .ToArray();
    }

    private static ProductInfo ReadProduct(string libraryRoot, string productId)
    {
        var manifestPath = LLMsPaths.ProductManifest(productId);
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(libraryRoot, manifestPath)));
        var latestText = document.RootElement.GetProperty("latest").GetString();
        if (!ProductVersion.TryParse(latestText, out var latest))
        {
            throw new InvalidOperationException($"{manifestPath} has an invalid latest version '{latestText}'.");
        }

        return new ProductInfo(productId, latest, VersionManifestInfo.Read(libraryRoot, productId, latest));
    }

    private static string BuildRootIndex(IReadOnlyList<ProductInfo> products)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"# {LibraryTitle}");
        builder.AppendLine();
        builder.AppendLine($"> {LibraryDescription}");
        builder.AppendLine();
        builder.AppendLine(LLMsLanguages.Get(LibraryLanguage).GeneratedMarker);
        builder.AppendLine();
        builder.AppendLine($"## {ProductsSectionTitle}");
        builder.AppendLine();
        foreach (var product in products)
        {
            var manifest = product.LatestManifest;
            var entry = LLMsPaths.ProductEntry(product.Id, manifest.DefaultLanguage, manifest.DefaultLanguage);
            var line = $"- [{GeneratedMarkdown.EscapeLinkText(manifest.DisplayName)}]({LLMsPaths.Relative(string.Empty, entry)})";
            var description = manifest.Description.FirstOrDefault(pair =>
                string.Equals(pair.Key, manifest.DefaultLanguage, StringComparison.Ordinal)).Value;
            builder.AppendLine(string.IsNullOrWhiteSpace(description) ? line : $"{line}: {description}");
        }

        return builder.ToString().ReplaceLineEndings("\n").TrimEnd() + "\n";
    }

    private static string BuildRootManifest(IReadOnlyList<ProductInfo> products)
    {
        return WriteJson(writer =>
        {
            writer.WriteNumber("schemaVersion", LLMsManifestWriter.SchemaVersion);
            writer.WriteStartArray("products");
            foreach (var product in products)
            {
                var manifest = product.LatestManifest;
                writer.WriteStartObject();
                writer.WriteString("id", product.Id);
                writer.WriteString("displayName", manifest.DisplayName);
                writer.WriteStartObject("description");
                foreach (var (language, text) in manifest.Description)
                {
                    writer.WriteString(language, text);
                }

                writer.WriteEndObject();
                writer.WriteString("defaultLanguage", manifest.DefaultLanguage);
                writer.WriteString("latest", product.Latest.ToString());
                writer.WriteString("manifest", LLMsPaths.ProductManifest(product.Id));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        });
    }

    private static string WriteJson(Action<Utf8JsonWriter> writeProperties)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, LLMsManifestWriter.WriterOptions))
        {
            writer.WriteStartObject();
            writeProperties(writer);
            writer.WriteEndObject();
        }

        return new UTF8Encoding(false).GetString(stream.ToArray()) + "\n";
    }

    /// <summary>Manifest paths are relative to the manifest's directory and carry no "./" prefix.</summary>
    private static string ManifestRelative(string fromDirectory, string path)
    {
        var relative = LLMsPaths.Relative(fromDirectory, path);
        return relative.StartsWith("./", StringComparison.Ordinal) ? relative[2..] : relative;
    }

    private sealed record ProductInfo(string Id, ProductVersion Latest, VersionManifestInfo LatestManifest);

    private sealed record VersionManifestInfo(
        string DisplayName,
        IReadOnlyList<KeyValuePair<string, string>> Description,
        string DefaultLanguage,
        IReadOnlyList<string> Languages)
    {
        public static VersionManifestInfo Read(string libraryRoot, string productId, ProductVersion version)
        {
            var path = LLMsPaths.VersionManifest(productId, version.ToString());
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(libraryRoot, path)));
            var root = document.RootElement;
            return new VersionManifestInfo(
                RequiredString(root, "displayName", path),
                root.GetProperty("description")
                    .EnumerateObject()
                    .Select(property => new KeyValuePair<string, string>(property.Name, property.Value.GetString() ?? string.Empty))
                    .ToArray(),
                RequiredString(root, "defaultLanguage", path),
                root.GetProperty("languages")
                    .EnumerateArray()
                    .Select(language => language.GetString() ?? string.Empty)
                    .ToArray());
        }

        private static string RequiredString(JsonElement element, string name, string path)
        {
            return element.TryGetProperty(name, out var property) && property.GetString() is { Length: > 0 } value
                ? value
                : throw new InvalidOperationException($"{path} is missing '{name}'.");
        }
    }
}
