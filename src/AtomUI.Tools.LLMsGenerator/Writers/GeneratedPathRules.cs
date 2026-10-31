using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Versioning;

namespace AtomUI.Tools.LLMsGenerator.Writers;

internal static class GeneratedPathRules
{
    /// <summary>
    /// Whether the library-relative <paramref name="path"/> has a generated shape inside the version directory
    /// <paramref name="versionRoot"/>; paths outside that directory are never generated paths of this version.
    /// </summary>
    public static bool IsGeneratedPath(string path, string versionRoot)
    {
        var prefix = $"{versionRoot.TrimEnd('/')}/";
        if (!path.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var relativeToVersion = path[prefix.Length..];
        return relativeToVersion is LLMsPaths.RootIndex or LLMsPaths.RootManifest ||
               relativeToVersion.StartsWith($"{LLMsPaths.ControlsDirectory}/", StringComparison.Ordinal) ||
               (!relativeToVersion.Contains('/', StringComparison.Ordinal) &&
                relativeToVersion.StartsWith("llms-", StringComparison.Ordinal) &&
                (relativeToVersion.EndsWith(".txt", StringComparison.Ordinal) ||
                 relativeToVersion.EndsWith(".md", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Whether <paramref name="versionName"/> under <paramref name="productId"/> is a published version: a SemVer
    /// directory name whose version manifest exists. Directories without a manifest are not versions.
    /// </summary>
    public static bool IsPublishedVersion(string libraryRoot, string productId, string? versionName)
    {
        return ProductVersion.TryParse(versionName, out var version) &&
               File.Exists(Path.Combine(libraryRoot, LLMsPaths.VersionManifest(productId, version.ToString())));
    }
}
