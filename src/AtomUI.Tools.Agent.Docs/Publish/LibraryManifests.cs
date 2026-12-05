using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using AtomUI.Tools.Agent.Docs.Render;
using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.Knowledge.Versioning;

namespace AtomUI.Tools.Agent.Docs.Publish;

internal sealed record Artifact(string Path, int Bytes, string Sha256, PageSection[]? Sections = null);
internal sealed record IndexArtifact(string Language, string Path, int Bytes, string Sha256);
internal sealed record AggregateArtifact(string Kind, string Language, string Path, int Bytes, string Sha256);
internal sealed record CategoryEntry(string Id, LocalizedText Titles);
internal sealed record PageFiles(string Summary, Artifact Index, Artifact? Semantic);
internal sealed record EntryManifest(string Id, string Entry, string DisplayName, string Category, string? Package,
    string Namespace, string? AxamlNamespace, string? SourcePath, Dictionary<string, PageFiles> Docs);
internal sealed record PageManifest(string Id, string Kind, Dictionary<string, Artifact> Docs);
internal sealed record VersionEntry(string Version, bool Prerelease, string Manifest);
internal sealed record ProductManifest(int SchemaVersion, string Product, string? Latest, VersionEntry[] Versions);
internal sealed record ProductEntry(string Id, string[]? Aliases, string DisplayName, LocalizedText Description,
    string DefaultLanguage, string[] Packages, string Latest, string Manifest);
internal sealed record RootManifest(int SchemaVersion, ProductEntry[] Products);
internal sealed record VersionManifest(int SchemaVersion, string Product, string DisplayName, string Version, string? SourceCommit,
    ExtractorKnowledge Generator, int Standard, string ConformanceLevel, ExtractorKnowledge Extractor, string[] Packages,
    Artifact Bundle, LocalizedText Description, string DefaultLanguage, string[] Languages, IndexArtifact[] Indexes,
    AggregateArtifact[] Aggregates, CategoryEntry[] Categories, EntryManifest[] Controls, EntryManifest[] Services, PageManifest[] Pages)
{
    public IEnumerable<Artifact> Artifacts() =>
        Indexes.Select(i => new Artifact(i.Path, i.Bytes, i.Sha256))
            .Concat(Aggregates.Select(a => new Artifact(a.Path, a.Bytes, a.Sha256))).Append(Bundle)
            .Concat(Controls.Concat(Services).SelectMany(c => c.Docs.Values).SelectMany(p => p.Semantic is null ? new[] { p.Index } : [p.Index, p.Semantic]))
            .Concat(Pages.SelectMany(p => p.Docs.Values));
}

internal static class LibraryJson
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new LocalizedTextConverter() },
    };

    public static byte[] Encode(string value) => Utf8.GetBytes(value);
    public static string ReadText(byte[] bytes) => Utf8.GetString(bytes);
    public static byte[] Normalize(byte[] bytes) => Encode(ReadText(bytes).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'));
    public static byte[] Write<T>(T manifest) => Encode(JsonSerializer.Serialize(manifest, Options) + "\n");

    public static T Read<T>(byte[] bytes, string source)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes);
            if (!document.RootElement.TryGetProperty("schemaVersion", out var schema) ||
                schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out var version) || version != 1)
                throw new InvalidDataException($"Unsupported schemaVersion in '{source}'.");
            return document.Deserialize<T>(Options) ?? throw new InvalidDataException($"Empty manifest '{source}'.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Invalid manifest '{source}': {error.Message}", error);
        }
    }

    public static Artifact Hash(string path, byte[] bytes, PageSection[]? sections = null)
    {
        var normalized = Normalize(bytes);
        return new Artifact(path, normalized.Length, Convert.ToHexStringLower(SHA256.HashData(normalized)), sections);
    }

    private sealed class LocalizedTextConverter : JsonConverter<LocalizedText>
    {
        public override LocalizedText Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            using var json = JsonDocument.ParseValue(ref reader);
            var text = new LocalizedText();
            foreach (var item in json.RootElement.EnumerateObject())
                text.Set(item.Name, item.Value.GetString() ?? throw new JsonException("Missing localized content."));
            return text;
        }

        public override void Write(Utf8JsonWriter writer, LocalizedText value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var (language, text) in value)
                writer.WriteString(language, text);
            writer.WriteEndObject();
        }
    }
}

internal sealed record RenderedVersion(BundleDocument Bundle, VersionManifest Manifest, Dictionary<string, byte[]> Files)
{
    public string Product => Bundle.Product.Id;
    public ProductVersion Version => ProductVersion.Parse(Bundle.Provenance.Version);
    public string Directory => $"{Product}/{Version}";

    public static RenderedVersion Build(BundleDocument bundle, byte[]? existingBundle = null)
    {
        var issues = BundleValidator.Validate(bundle);
        if (issues.Count > 0)
            throw new InvalidDataException(string.Join(Environment.NewLine, issues));
        if (bundle.Product.Visibility != "public")
            throw new InvalidDataException($"Product '{bundle.Product.Id}' is not public.");
        PublicationPath.RequireId(bundle.Product.Id);
        var model = new DocumentPages(bundle);
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var entryManifests = model.Entries.Select(entry => new EntryManifest(entry.Slug, entry.Entry.Id, entry.Entry.Name,
            entry.Category, entry.Assembly?.PackageId, entry.Entry.Namespace, entry.Xmlns?.Uri, entry.Source,
            entry.Index.ToDictionary(p => p.Language, p =>
            {
                var semantic = entry.Semantic.SingleOrDefault(s => s.Language == p.Language);
                return new PageFiles(p.Summary, AddPage(p), semantic is null ? null : AddPage(semantic));
            }, StringComparer.Ordinal))).ToArray();
        var pages = model.Product.Select(p => new PageManifest(p.Id, p.Kind,
            p.Pages.ToDictionary(page => page.Language, AddPage, StringComparer.Ordinal))).ToArray();
        var indexes = model.Languages.Select(language =>
        {
            var path = IndexRenderer.IndexPath(language, bundle.Product.DefaultLanguage);
            var artifact = Add(path, LibraryJson.Encode(IndexRenderer.VersionIndex(model, language)));
            return new IndexArtifact(language, artifact.Path, artifact.Bytes, artifact.Sha256);
        }).ToArray();
        var aggregates = model.Languages.SelectMany(language => new[] { "full", "small", "semantic" }.Select(kind =>
        {
            var path = $"llms-{kind}-{language}." + (kind == "semantic" ? "md" : "txt");
            var artifact = Add(path, LibraryJson.Encode(IndexRenderer.Aggregate(model, language, kind)));
            return new AggregateArtifact(kind, language, artifact.Path, artifact.Bytes, artifact.Sha256);
        })).ToArray();
        var content = Add("bundle.json", existingBundle ?? LibraryJson.Encode(BundleJsonWriter.Write(bundle)));
        var categories = model.Entries.DistinctBy(e => e.Category).Select(entry =>
        {
            var titles = new LocalizedText();
            foreach (var language in model.Languages)
                titles.Set(language, IndexRenderer.CategoryTitle(model, entry, language));
            return new CategoryEntry(entry.Category, titles);
        }).ToArray();
        var manifest = new VersionManifest(1, bundle.Product.Id, bundle.Product.DisplayName, bundle.Provenance.Version,
            bundle.Provenance.SourceCommit, Generator(), bundle.Provenance.Standard, bundle.Provenance.ConformanceLevel,
            bundle.Provenance.Extractor, bundle.Assemblies.Select(a => a.PackageId).OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToArray(),
            content, bundle.Product.Description, bundle.Product.DefaultLanguage, model.Languages, indexes, aggregates,
            categories, entryManifests.Where((_, i) => model.Entries[i].Entry.Kind == "control").ToArray(),
            entryManifests.Where((_, i) => model.Entries[i].Entry.Kind == "service").ToArray(), pages);
        Add("manifest.json", LibraryJson.Write(manifest));
        return new RenderedVersion(bundle, manifest, files);

        Artifact AddPage(Page page)
        {
            var parsed = DocumentPages.SplitGuide(page.Content).Sections;
            if (parsed.Select(p => p.Section.Title).SequenceEqual(page.Sections.Select(s => s.Section.Title)) is false)
                throw new InvalidDataException($"Unexpected H2 structure in '{page.Path}'.");
            return Add(page.Path, LibraryJson.Encode(page.Content), page.Sections.Select(s => s.Section).ToArray());
        }

        Artifact Add(string path, byte[] bytes, PageSection[]? sections = null)
        {
            PublicationPath.RequireRelative(path);
            if (!files.TryAdd(path, bytes))
                throw new InvalidDataException($"Duplicate generated path '{path}' in '{bundle.Product.Id}'.");
            return LibraryJson.Hash(path, bytes, sections);
        }
    }

    public ProductEntry Describe() => new(Product, Bundle.Product.Aliases.Count == 0 ? null : Bundle.Product.Aliases.ToArray(),
        Manifest.DisplayName, Manifest.Description, Manifest.DefaultLanguage, Manifest.Packages, Manifest.Version, $"{Product}/manifest.json");

    private static ExtractorKnowledge Generator()
    {
        var assembly = typeof(RenderedVersion).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
            ?? assembly.GetName().Version!.ToString(3);
        return new ExtractorKnowledge { Name = "atomui-agent-docs", Version = version };
    }
}
