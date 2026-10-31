using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Config;
using AtomUI.Tools.LLMsGenerator.Localization;
using AtomUI.Tools.LLMsGenerator.Markdown;
using AtomUI.Tools.LLMsGenerator.Reader;

namespace AtomUI.Tools.LLMsGenerator.Writers;

/// <summary>Writes the version-level manifest.json (see docs/reference/llms/manifest-schema.md).</summary>
public static class LLMsManifestWriter
{
    public const int SchemaVersion = 1;

    public const string GeneratorName = "atomui-llms-gen";

    public static JsonWriterOptions WriterOptions { get; } = new()
    {
        Indented = true,
        IndentCharacter = ' ',
        IndentSize = 2,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    /// Builds the manifest of one product version. <paramref name="versionFiles"/> are the library-relative files
    /// already generated for the version (everything except the manifest itself); hashes are taken from them.
    /// </summary>
    public static string WriteVersionManifest(
        IReadOnlyList<ControlDocModel> models,
        IReadOnlyList<GeneratedLLMsFile> versionFiles,
        LLMsGeneratorConfig config,
        LLMsBuildInfo build)
    {
        var product = ControlInventory.SanitizeProjectId(config.ProjectId);
        var version = build.Version.ToString();
        var versionRoot = LLMsPaths.VersionRoot(product, version);
        var defaultLanguage = config.DefaultLanguage;
        var languages = new[] { defaultLanguage };
        var filesByPath = versionFiles.ToDictionary(file => file.Path, file => file.Content, StringComparer.Ordinal);
        var groups = LLMsIndexWriter.GroupByCategory(models, config, defaultLanguage);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", SchemaVersion);
            writer.WriteString("product", product);
            writer.WriteString("displayName", config.DisplayName);
            writer.WriteString("version", version);
            if (!string.IsNullOrEmpty(build.SourceCommit))
            {
                writer.WriteString("sourceCommit", build.SourceCommit);
            }

            writer.WriteStartObject("generator");
            writer.WriteString("name", GeneratorName);
            writer.WriteString("version", build.GeneratorVersion);
            writer.WriteEndObject();

            writer.WriteStartObject("description");
            foreach (var (language, text) in config.Description)
            {
                writer.WriteString(language, text);
            }

            writer.WriteEndObject();
            writer.WriteString("defaultLanguage", defaultLanguage);
            writer.WriteStartArray("languages");
            foreach (var language in languages)
            {
                writer.WriteStringValue(language);
            }

            writer.WriteEndArray();

            writer.WriteStartArray("indexes");
            foreach (var language in languages)
            {
                var path = LLMsPaths.VersionIndex(product, version, language, defaultLanguage);
                writer.WriteStartObject();
                writer.WriteString("language", language);
                WriteFile(writer, versionRoot, path, Content(filesByPath, path));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WriteStartArray("aggregates");
            foreach (var language in languages)
            {
                foreach (var kind in new[] { LLMsAggregateKind.Full, LLMsAggregateKind.Small, LLMsAggregateKind.Semantic })
                {
                    var path = LLMsPaths.Aggregate(product, version, kind, language);
                    writer.WriteStartObject();
                    writer.WriteString("kind", LLMsPaths.KindName(kind));
                    writer.WriteString("language", language);
                    WriteFile(writer, versionRoot, path, Content(filesByPath, path));
                    writer.WriteEndObject();
                }
            }

            writer.WriteEndArray();

            writer.WriteStartArray("categories");
            foreach (var group in groups)
            {
                writer.WriteStartObject();
                writer.WriteString("id", group.CategoryId);
                writer.WriteStartObject("titles");
                foreach (var language in languages)
                {
                    writer.WriteString(language, config.GetCategoryTitle(group.CategoryId, language));
                }

                writer.WriteEndObject();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WriteStartArray("controls");
            foreach (var group in groups)
            {
                foreach (var model in group.Models)
                {
                    WriteControl(writer, model, models, languages, versionRoot, filesByPath);
                }
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return new UTF8Encoding(false).GetString(stream.ToArray()) + "\n";
    }

    private static void WriteControl(
        Utf8JsonWriter writer,
        ControlDocModel model,
        IReadOnlyList<ControlDocModel> models,
        IReadOnlyList<string> languages,
        string versionRoot,
        IReadOnlyDictionary<string, string> filesByPath)
    {
        writer.WriteStartObject();
        writer.WriteString("id", model.ControlName);
        writer.WriteString("displayName", model.DisplayName);
        writer.WriteString("category", model.Category);
        WriteOptional(writer, "package", model.PackageName);
        WriteOptional(writer, "namespace", model.DotNetNamespace);
        WriteOptional(writer, "axamlNamespace", model.AxamlNamespace);
        WriteOptional(writer, "sourcePath", model.SourceOverviewRelativePath.Replace('\\', '/'));

        writer.WriteStartObject("docs");
        foreach (var language in languages)
        {
            var localized = models.FirstOrDefault(other =>
                string.Equals(other.ControlName, model.ControlName, StringComparison.Ordinal) &&
                string.Equals(other.Language, language, StringComparison.Ordinal));
            if (localized is null)
            {
                continue;
            }

            writer.WriteStartObject(language);
            WriteOptional(writer, "summary", localized.Summary);
            WriteDoc(writer, "index", localized.OutputIndexPath, language, versionRoot, filesByPath);
            WriteDoc(writer, "semantic", localized.OutputSemanticPath, language, versionRoot, filesByPath);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteDoc(
        Utf8JsonWriter writer,
        string propertyName,
        string path,
        string language,
        string versionRoot,
        IReadOnlyDictionary<string, string> filesByPath)
    {
        var content = Content(filesByPath, path);
        var copy = LLMsLanguages.Get(language);
        writer.WriteStartObject(propertyName);
        WriteFile(writer, versionRoot, path, content);
        writer.WriteStartArray("sections");
        foreach (var section in GeneratedMarkdown.SplitH2(content))
        {
            var id = LLMsLanguages.SectionIdForTitle(copy, section.Title) ??
                     throw new InvalidOperationException(
                         $"Generated file {path} has a section title '{section.Title}' without a section id.");
            writer.WriteStartObject();
            writer.WriteString("id", id);
            writer.WriteString("title", section.Title);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteFile(Utf8JsonWriter writer, string versionRoot, string path, string content)
    {
        writer.WriteString("path", LLMsPaths.Relative(versionRoot, path)[2..]);
        writer.WriteNumber("bytes", LLMsHash.ByteCount(content));
        writer.WriteString("sha256", LLMsHash.Sha256(content));
    }

    private static void WriteOptional(Utf8JsonWriter writer, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            writer.WriteString(name, value);
        }
    }

    private static string Content(IReadOnlyDictionary<string, string> filesByPath, string path)
    {
        return filesByPath.TryGetValue(path, out var content)
            ? content
            : throw new InvalidOperationException($"Manifest references {path}, which was not generated.");
    }
}
