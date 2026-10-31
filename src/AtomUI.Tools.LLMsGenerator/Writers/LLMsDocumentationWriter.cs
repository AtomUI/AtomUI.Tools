using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Config;
using AtomUI.Tools.LLMsGenerator.Reader;

namespace AtomUI.Tools.LLMsGenerator.Writers;

public static class LLMsDocumentationWriter
{
    public static IReadOnlyList<GeneratedLLMsFile> WriteAll(
        IReadOnlyList<ControlDocModel> models,
        LLMsGeneratorConfig config)
    {
        var projectRoot = ControlInventory.SanitizeProjectId(config.ProjectId);
        var language = config.DefaultLanguage;
        var languageLabel = language.ToUpperInvariant();

        var files = new List<GeneratedLLMsFile>();
        foreach (var model in models)
        {
            files.Add(new GeneratedLLMsFile(model.OutputIndexPath, LLMsControlWriter.Write(model)));
            files.Add(new GeneratedLLMsFile(model.OutputSemanticPath, LLMsSemanticWriter.Write(model)));
        }

        files.Add(new GeneratedLLMsFile($"{projectRoot}/llms.txt", LLMsIndexWriter.Write(models, config)));
        files.Add(new GeneratedLLMsFile($"{projectRoot}/llms-full-{language}.txt",
            LLMsAggregateWriter.Write($"{config.DisplayName} Full {languageLabel}", files, projectRoot, $"index-{language}.md")));
        files.Add(new GeneratedLLMsFile($"{projectRoot}/llms-semantic-{language}.md",
            LLMsAggregateWriter.Write($"{config.DisplayName} Semantic {languageLabel}", files, projectRoot, $"semantic-{language}.md")));
        return files;
    }

    public static void WriteFiles(
        string targetRoot,
        IReadOnlyList<GeneratedLLMsFile> files,
        string projectId)
    {
        PruneStaleGeneratedFiles(targetRoot, projectId, files);

        foreach (var file in files)
        {
            var path = Path.Combine(targetRoot, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file.Content);
        }
    }

    private static void PruneStaleGeneratedFiles(
        string targetRoot,
        string projectId,
        IReadOnlyList<GeneratedLLMsFile> files)
    {
        var expectedPaths = files.Select(file => file.Path).ToHashSet(StringComparer.Ordinal);
        var projectRoot = Path.Combine(targetRoot, projectId);
        if (!Directory.Exists(projectRoot))
        {
            return;
        }

        foreach (var path in Directory.GetFiles(projectRoot, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(targetRoot, path).Replace(Path.DirectorySeparatorChar, '/');
            if (GeneratedPathRules.IsGeneratedPath(relativePath, projectId) && !expectedPaths.Contains(relativePath))
            {
                File.Delete(path);
            }
        }

        var controlsRoot = Path.Combine(projectRoot, "controls");
        if (!Directory.Exists(controlsRoot))
        {
            return;
        }

        foreach (var directory in Directory.GetDirectories(controlsRoot, "*", SearchOption.AllDirectories)
                                           .OrderByDescending(directory => directory.Length))
        {
            if (!Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory);
            }
        }
    }
}
