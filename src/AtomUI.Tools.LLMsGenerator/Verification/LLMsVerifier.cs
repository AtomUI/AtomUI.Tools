using System.Text.Json;
using System.Text.RegularExpressions;
using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Config;
using AtomUI.Tools.LLMsGenerator.Localization;
using AtomUI.Tools.LLMsGenerator.Reader;
using AtomUI.Tools.LLMsGenerator.Versioning;
using AtomUI.Tools.LLMsGenerator.Writers;

namespace AtomUI.Tools.LLMsGenerator.Verification;

public static partial class LLMsVerifier
{
    public static IReadOnlyList<string> ValidateSource(ControlDocModel model)
    {
        var diagnostics = new List<string>();

        if (!model.HasExplicitMetadata)
        {
            diagnostics.Add($"{model.ControlName}: overview.md lacks package / namespace / Gallery / status metadata.");
        }

        var language = LLMsLanguages.Get(model.Language);
        if (string.IsNullOrWhiteSpace(model.Summary))
        {
            diagnostics.Add($"{model.ControlName}: overview.md lacks summary ({language.SummaryKey}).");
        }
        else
        {
            if (model.Summary.Length > language.SummaryMaxLength)
            {
                diagnostics.Add($"{model.ControlName}: summary exceeds {language.SummaryMaxLength} characters.");
            }

            if (model.Summary.Contains('\n', StringComparison.Ordinal) ||
                model.Summary.Contains("](", StringComparison.Ordinal))
            {
                diagnostics.Add($"{model.ControlName}: summary must be a single line without links.");
            }
        }

        if (!model.HasExplicitExportSourceTable)
        {
            diagnostics.Add($"{model.ControlName}: overview.md lacks LLMS export source table.");
        }

        if (!model.HasExplicitSemanticParts)
        {
            diagnostics.Add($"{model.ControlName}: control docs lack explicit LLMS semantic parts.");
        }

        if (!model.HasTokenDoc && !model.HasExplicitTokenSourceDescription)
        {
            diagnostics.Add($"{model.ControlName}: token.md is absent and overview.md does not explain token absence or reuse.");
        }

        if (model.OutputIndexPath != LLMsPaths.ControlIndex(model.ProjectId, model.Version, model.ControlName, model.Language))
        {
            diagnostics.Add($"{model.ControlName}: generated output path is not <product>/<version>/controls/<control>/index-<lang>.md.");
        }

        if (model.OutputSemanticPath != LLMsPaths.ControlSemantic(model.ProjectId, model.Version, model.ControlName, model.Language))
        {
            diagnostics.Add($"{model.ControlName}: generated output path is not <product>/<version>/controls/<control>/semantic-<lang>.md.");
        }

        return diagnostics;
    }

    public static IReadOnlyList<string> ValidateGeneratedContent(
        string path,
        string content,
        IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)
    {
        var diagnostics = new List<string>();
        // manifest.json is machine-readable JSON and cannot carry the human-facing generated marker.
        var isManifest = path.EndsWith($"/{LLMsPaths.RootManifest}", StringComparison.Ordinal);
        if (!isManifest && !LLMsLanguages.SupportedCodes.Any(code =>
                content.Contains(LLMsLanguages.Get(code).GeneratedMarker, StringComparison.Ordinal)))
        {
            diagnostics.Add($"{path}: generated marker is missing.");
        }

        if (LanguageDirectoryRegex().IsMatch(content))
        {
            diagnostics.Add($"{path}: stale language-in-directory path found.");
        }

        if (PlaceholderRegex().IsMatch(content))
        {
            diagnostics.Add($"{path}: placeholder marker found.");
        }

        if (LLMsTxtStructure.IsIndexFile(path))
        {
            diagnostics.AddRange(LLMsTxtStructure.Validate(path, content));
        }

        foreach (var forbiddenPattern in forbiddenPatterns)
        {
            if (forbiddenPattern.Pattern.IsMatch(content))
            {
                diagnostics.Add($"{path}: forbidden pattern matched ({forbiddenPattern.Label}).");
            }
        }

        return diagnostics;
    }

    public static IReadOnlyList<string> VerifyGeneratedFiles(
        string libraryRoot,
        IReadOnlyList<GeneratedLLMsFile> expectedFiles,
        string versionRoot,
        IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)
    {
        var diagnostics = new List<string>();
        var expectedPaths = expectedFiles.Select(file => file.Path).ToHashSet(StringComparer.Ordinal);

        foreach (var file in expectedFiles)
        {
            diagnostics.AddRange(ValidateGeneratedContent(file.Path, file.Content, forbiddenPatterns));

            var absolutePath = Path.Combine(libraryRoot, file.Path);
            if (!File.Exists(absolutePath))
            {
                diagnostics.Add($"{file.Path}: generated file is missing.");
                continue;
            }

            var actual = File.ReadAllText(absolutePath).ReplaceLineEndings("\n");
            if (actual != file.Content.ReplaceLineEndings("\n"))
            {
                diagnostics.Add($"{file.Path}: generated file is stale.");
            }
        }

        var versionDirectory = Path.Combine(libraryRoot, versionRoot);
        if (Directory.Exists(versionDirectory))
        {
            foreach (var path in Directory.GetFiles(versionDirectory, "*", SearchOption.AllDirectories))
            {
                var relativePath = Path.GetRelativePath(libraryRoot, path).Replace(Path.DirectorySeparatorChar, '/');
                if (GeneratedPathRules.IsGeneratedPath(relativePath, versionRoot) && !expectedPaths.Contains(relativePath))
                {
                    diagnostics.Add($"{relativePath}: stale generated file found.");
                }
            }
        }

        return diagnostics;
    }

    /// <summary>
    /// Rebuilds the product entries, product manifest, library-root index and library manifest from disk and
    /// compares them with what is written (line endings normalized to LF, so CRLF checkouts verify).
    /// </summary>
    public static IReadOnlyList<string> VerifyLibraryIndexes(string libraryRoot, string productId)
    {
        var productFiles = LLMsLibraryIndexWriter.BuildProductFiles(libraryRoot, productId);
        if (productFiles.Count == 0)
        {
            return [$"{LLMsPaths.ProductEntry(productId, string.Empty, string.Empty)} is missing: {productId} has no generated version."];
        }

        var diagnostics = new List<string>();
        foreach (var file in productFiles.Concat(LLMsLibraryIndexWriter.BuildRootFiles(libraryRoot)))
        {
            var path = Path.Combine(libraryRoot, file.Path);
            if (!File.Exists(path))
            {
                diagnostics.Add($"{file.Path} is missing.");
            }
            else if (File.ReadAllText(path).ReplaceLineEndings("\n") != file.Content.ReplaceLineEndings("\n"))
            {
                diagnostics.Add($"{file.Path} is stale.");
            }
        }

        return diagnostics;
    }

    /// <summary>
    /// Every relative link of every generated index on disk that <paramref name="productId"/> is responsible for
    /// (see <see cref="IsGeneratedIndex"/>) must resolve to an existing file, and links of files inside a version
    /// directory must stay inside that directory. Stray llms*.txt files elsewhere in the library are not scanned.
    /// </summary>
    public static IReadOnlyList<string> VerifyLinks(string libraryRoot, string productId)
    {
        var contents = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in EnumerateIndexCandidates(libraryRoot, productId))
        {
            var relativePath = Path.GetRelativePath(libraryRoot, path).Replace(Path.DirectorySeparatorChar, '/');
            if (IsGeneratedIndex(libraryRoot, productId, relativePath))
            {
                contents[relativePath] = File.ReadAllText(path);
            }
        }

        return VerifyLinkTargets(libraryRoot, contents, new HashSet<string>(StringComparer.Ordinal));
    }

    /// <summary>
    /// Link check of the index files among the in-memory <paramref name="files"/> (before they are written):
    /// targets resolve against <paramref name="files"/> or the existing library, and links of files inside a
    /// version directory must stay inside that directory.
    /// </summary>
    public static IReadOnlyList<string> VerifyFileLinks(string libraryRoot, IReadOnlyList<GeneratedLLMsFile> files)
    {
        var contents = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in files.Where(file => LLMsTxtStructure.IsIndexFile(file.Path)))
        {
            contents[file.Path] = file.Content;
        }

        return VerifyLinkTargets(libraryRoot, contents, files.Select(file => file.Path).ToHashSet(StringComparer.Ordinal));
    }

    /// <summary>
    /// Whether the library-relative <paramref name="path"/> is an index the generator owns for
    /// <paramref name="productId"/>: the library-root <c>llms.txt</c>, a product entry <c>&lt;P&gt;/llms*.txt</c>
    /// (product manifest present), or a version index <c>&lt;P&gt;/&lt;SemVer&gt;/llms*.txt</c> of a published
    /// version (version manifest present).
    /// </summary>
    public static bool IsGeneratedIndex(string libraryRoot, string productId, string path)
    {
        var segments = path.Split('/');
        return segments.Length switch
        {
            1 => string.Equals(path, LLMsPaths.RootIndex, StringComparison.Ordinal),
            2 => string.Equals(segments[0], productId, StringComparison.Ordinal) &&
                 LLMsTxtStructure.IsIndexFile(path) &&
                 File.Exists(Path.Combine(libraryRoot, LLMsPaths.ProductManifest(productId))),
            3 => string.Equals(segments[0], productId, StringComparison.Ordinal) &&
                 LLMsTxtStructure.IsIndexFile(path) &&
                 GeneratedPathRules.IsPublishedVersion(libraryRoot, productId, segments[1]),
            _ => false
        };
    }

    /// <summary>Top-level llms*.txt of the library root, the product directory and its direct subdirectories.</summary>
    private static IEnumerable<string> EnumerateIndexCandidates(string libraryRoot, string productId)
    {
        if (!Directory.Exists(libraryRoot))
        {
            yield break;
        }

        foreach (var path in Directory.GetFiles(libraryRoot, "llms*.txt"))
        {
            yield return path;
        }

        var productDirectory = Path.Combine(libraryRoot, productId);
        if (!Directory.Exists(productDirectory))
        {
            yield break;
        }

        foreach (var directory in Directory.GetDirectories(productDirectory).Prepend(productDirectory))
        {
            foreach (var path in Directory.GetFiles(directory, "llms*.txt"))
            {
                yield return path;
            }
        }
    }

    private static IReadOnlyList<string> VerifyLinkTargets(
        string libraryRoot,
        SortedDictionary<string, string> contents,
        IReadOnlySet<string> providedPaths)
    {
        var diagnostics = new List<string>();
        foreach (var (path, content) in contents)
        {
            var directory = path.Contains('/', StringComparison.Ordinal) ? path[..path.LastIndexOf('/')] : string.Empty;
            var versionRoot = FindVersionRoot(path);
            foreach (var url in ExtractLinks(content))
            {
                var target = ResolveLink(directory, url);
                if (versionRoot is not null &&
                    (target is null || !target.StartsWith($"{versionRoot}/", StringComparison.Ordinal)))
                {
                    diagnostics.Add($"{path}: link leaves version directory {url}.");
                }
                else if (target is null ||
                         !(providedPaths.Contains(target) ||
                           File.Exists(Path.Combine(libraryRoot, target)) ||
                           Directory.Exists(Path.Combine(libraryRoot, target))))
                {
                    diagnostics.Add($"{path}: broken link {url}.");
                }
            }
        }

        return diagnostics;
    }

    /// <summary>
    /// Every file listed by a version manifest of <paramref name="productId"/> (as named by the product manifest)
    /// must exist and match the recorded <c>bytes</c> and <c>sha256</c> of its LF-normalized content.
    /// </summary>
    public static IReadOnlyList<string> VerifyManifestIntegrity(string libraryRoot, string productId)
    {
        var productManifestPath = Path.Combine(libraryRoot, LLMsPaths.ProductManifest(productId));
        if (!File.Exists(productManifestPath))
        {
            // A missing product manifest is reported by VerifyLibraryIndexes.
            return [];
        }

        var diagnostics = new List<string>();
        using var productManifest = JsonDocument.Parse(File.ReadAllText(productManifestPath));
        if (!productManifest.RootElement.TryGetProperty("versions", out var versions) ||
            versions.ValueKind != JsonValueKind.Array)
        {
            return [$"{LLMsPaths.ProductManifest(productId)}: product manifest has no versions array."];
        }

        foreach (var version in versions.EnumerateArray())
        {
            if (!version.TryGetProperty("manifest", out var manifestProperty) ||
                manifestProperty.GetString() is not { } manifestRelative)
            {
                continue;
            }

            var manifestPath = $"{productId}/{manifestRelative}";
            var manifestFile = Path.Combine(libraryRoot, manifestPath);
            if (!File.Exists(manifestFile))
            {
                diagnostics.Add($"{manifestPath}: version manifest is missing.");
                continue;
            }

            var versionDirectory = manifestPath[..manifestPath.LastIndexOf('/')];
            using var manifest = JsonDocument.Parse(File.ReadAllText(manifestFile));
            foreach (var entry in EnumerateFileEntries(manifest.RootElement))
            {
                var path = $"{versionDirectory}/{entry.Path}";
                var absolutePath = Path.Combine(libraryRoot, path);
                if (!File.Exists(absolutePath))
                {
                    diagnostics.Add($"{path}: file listed in manifest is missing.");
                    continue;
                }

                var content = File.ReadAllText(absolutePath);
                if (LLMsHash.ByteCount(content) != entry.Bytes)
                {
                    diagnostics.Add($"{path}: manifest mismatch (bytes).");
                }

                if (!string.Equals(LLMsHash.Sha256(content), entry.Sha256, StringComparison.Ordinal))
                {
                    diagnostics.Add($"{path}: manifest mismatch (sha256).");
                }
            }
        }

        return diagnostics;
    }

    private static IEnumerable<(string Path, long Bytes, string Sha256)> EnumerateFileEntries(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("path", out var path) && path.ValueKind == JsonValueKind.String &&
                element.TryGetProperty("bytes", out var bytes) && bytes.ValueKind == JsonValueKind.Number &&
                element.TryGetProperty("sha256", out var sha256) && sha256.ValueKind == JsonValueKind.String)
            {
                yield return (path.GetString()!, bytes.GetInt64(), sha256.GetString()!);
            }

            foreach (var property in element.EnumerateObject())
            {
                foreach (var entry in EnumerateFileEntries(property.Value))
                {
                    yield return entry;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var entry in EnumerateFileEntries(item))
                {
                    yield return entry;
                }
            }
        }
    }

    /// <summary>"&lt;P&gt;/&lt;SemVer&gt;" when the library-relative <paramref name="path"/> lies inside a version directory.</summary>
    private static string? FindVersionRoot(string path)
    {
        var segments = path.Split('/');
        return segments.Length >= 3 && ProductVersion.TryParse(segments[1], out _)
            ? $"{segments[0]}/{segments[1]}"
            : null;
    }

    private static IEnumerable<string> ExtractLinks(string content)
    {
        foreach (Match match in LinkTargetRegex().Matches(content))
        {
            var url = match.Groups["url"].Value;
            if (!ExternalSchemeRegex().IsMatch(url))
            {
                yield return url;
            }
        }
    }

    /// <summary>Library-relative target of <paramref name="url"/>, or null when it escapes the library root.</summary>
    private static string? ResolveLink(string directory, string url)
    {
        var end = url.IndexOfAny(['#', '?']);
        var linkPath = end >= 0 ? url[..end] : url;
        var segments = new List<string>(directory.Split('/', StringSplitOptions.RemoveEmptyEntries));
        foreach (var segment in linkPath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (segments.Count == 0)
                {
                    return null;
                }

                segments.RemoveAt(segments.Count - 1);
            }
            else
            {
                segments.Add(segment);
            }
        }

        return string.Join("/", segments);
    }

    [GeneratedRegex(@"\]\((?<url>[^)\s#][^)\s]*)\)", RegexOptions.CultureInvariant)]
    private static partial Regex LinkTargetRegex();

    [GeneratedRegex(@"^[a-zA-Z][a-zA-Z0-9+.-]*:", RegexOptions.CultureInvariant)]
    private static partial Regex ExternalSchemeRegex();

    [GeneratedRegex(@"-[a-z][a-z]/(?:index|semantic)-[a-z][a-z]\.md", RegexOptions.IgnoreCase)]
    private static partial Regex LanguageDirectoryRegex();

    [GeneratedRegex(@"\b(?:TODO|TBD)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PlaceholderRegex();

}
