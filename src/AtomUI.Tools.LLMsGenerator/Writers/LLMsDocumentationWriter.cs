using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Config;
using AtomUI.Tools.LLMsGenerator.Reader;

namespace AtomUI.Tools.LLMsGenerator.Writers;

public static class LLMsDocumentationWriter
{
    public static IReadOnlyList<GeneratedLLMsFile> WriteAll(
        IReadOnlyList<ControlDocModel> models,
        LLMsGeneratorConfig config,
        LLMsBuildInfo build)
    {
        var product = ControlInventory.SanitizeProjectId(config.ProjectId);
        var version = build.Version.ToString();
        var language = config.DefaultLanguage;

        var controlFiles = new List<GeneratedLLMsFile>();
        foreach (var model in models)
        {
            controlFiles.Add(new GeneratedLLMsFile(model.OutputIndexPath, LLMsControlWriter.Write(model)));
            controlFiles.Add(new GeneratedLLMsFile(model.OutputSemanticPath, LLMsSemanticWriter.Write(model)));
        }

        var files = new List<GeneratedLLMsFile>(controlFiles);
        files.Add(new GeneratedLLMsFile(
            LLMsPaths.VersionIndex(product, version, language, config.DefaultLanguage),
            LLMsIndexWriter.Write(models, config, build, language)));
        foreach (var kind in new[] { LLMsAggregateKind.Full, LLMsAggregateKind.Small, LLMsAggregateKind.Semantic })
        {
            files.Add(new GeneratedLLMsFile(
                LLMsPaths.Aggregate(product, version, kind, language),
                LLMsAggregateWriter.Write(kind, models, controlFiles, config, build, language)));
        }

        files.Add(new GeneratedLLMsFile(
            LLMsPaths.VersionManifest(product, version),
            LLMsManifestWriter.WriteVersionManifest(models, files, config, build)));
        return files;
    }

    /// <summary>
    /// Writes one product version into <paramref name="libraryRoot"/>. Only <paramref name="versionRoot"/>
    /// (library-relative) is touched: stale generated-shape files inside it are removed, everything else is left alone.
    /// </summary>
    public static void WriteVersion(
        string libraryRoot,
        string versionRoot,
        IReadOnlyList<GeneratedLLMsFile> files,
        bool force)
    {
        var outsideFile = files.FirstOrDefault(file => !GeneratedPathRules.IsGeneratedPath(file.Path, versionRoot));
        if (outsideFile is not null)
        {
            throw new InvalidOperationException(
                $"Generated file {outsideFile.Path} is outside the version directory {versionRoot}.");
        }

        var versionDirectory = Path.Combine(libraryRoot, versionRoot);
        if (Directory.Exists(versionDirectory))
        {
            if (!force)
            {
                var version = versionRoot.TrimEnd('/').Split('/')[^1];
                throw new InvalidOperationException($"Version {version} already published: {versionRoot}");
            }

            PruneStaleGeneratedFiles(libraryRoot, versionRoot, files);
        }

        foreach (var file in files)
        {
            var path = Path.Combine(libraryRoot, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file.Content);
        }
    }

    private static void PruneStaleGeneratedFiles(
        string libraryRoot,
        string versionRoot,
        IReadOnlyList<GeneratedLLMsFile> files)
    {
        var expectedPaths = files.Select(file => file.Path).ToHashSet(StringComparer.Ordinal);
        var versionDirectory = Path.Combine(libraryRoot, versionRoot);
        foreach (var path in Directory.GetFiles(versionDirectory, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(libraryRoot, path).Replace(Path.DirectorySeparatorChar, '/');
            if (GeneratedPathRules.IsGeneratedPath(relativePath, versionRoot) && !expectedPaths.Contains(relativePath))
            {
                File.Delete(path);
            }
        }

        var controlsDirectory = Path.Combine(versionDirectory, LLMsPaths.ControlsDirectory);
        if (!Directory.Exists(controlsDirectory))
        {
            return;
        }

        foreach (var directory in Directory.GetDirectories(controlsDirectory, "*", SearchOption.AllDirectories)
                                           .OrderByDescending(directory => directory.Length))
        {
            if (!Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory);
            }
        }
    }
}
