using System.Text.RegularExpressions;
using AtomUI.Tools.LLMsGenerator.Config;
using AtomUI.Tools.LLMsGenerator.Reader;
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

        if (model.OutputIndexPath != $"{model.ProjectId}/controls/{model.ControlName}/index-{model.Language}.md")
        {
            diagnostics.Add($"{model.ControlName}: generated output path is not <projectId>/controls/<control>/index-<lang>.md.");
        }

        if (model.OutputSemanticPath != $"{model.ProjectId}/controls/{model.ControlName}/semantic-{model.Language}.md")
        {
            diagnostics.Add($"{model.ControlName}: generated output path is not <projectId>/controls/<control>/semantic-<lang>.md.");
        }

        return diagnostics;
    }

    public static IReadOnlyList<string> ValidateGeneratedContent(
        string path,
        string content,
        IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)
    {
        var diagnostics = new List<string>();
        if (!content.Contains(LLMsWriterConstants.GeneratedMarker, StringComparison.Ordinal))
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
        string targetRoot,
        IReadOnlyList<GeneratedLLMsFile> expectedFiles,
        string projectId,
        IReadOnlyList<LLMsForbiddenPattern> forbiddenPatterns)
    {
        var diagnostics = new List<string>();
        var expectedPaths = expectedFiles.Select(file => file.Path).ToHashSet(StringComparer.Ordinal);

        foreach (var file in expectedFiles)
        {
            diagnostics.AddRange(ValidateGeneratedContent(file.Path, file.Content, forbiddenPatterns));

            var absolutePath = Path.Combine(targetRoot, file.Path);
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

        var projectRoot = Path.Combine(targetRoot, projectId);
        if (Directory.Exists(projectRoot))
        {
            foreach (var path in Directory.GetFiles(projectRoot, "*", SearchOption.AllDirectories))
            {
                var relativePath = Path.GetRelativePath(targetRoot, path).Replace(Path.DirectorySeparatorChar, '/');
                if (GeneratedPathRules.IsGeneratedPath(relativePath, projectId) && !expectedPaths.Contains(relativePath))
                {
                    diagnostics.Add($"{relativePath}: stale generated file found.");
                }
            }
        }

        return diagnostics;
    }

    public static IReadOnlyList<string> VerifyRepositoryIndex(string targetRoot)
    {
        var indexPath = Path.Combine(targetRoot, LLMsRepositoryIndexWriter.RepositoryIndexFileName);
        if (!File.Exists(indexPath))
        {
            return [$"{LLMsRepositoryIndexWriter.RepositoryIndexFileName}: repository index is missing."];
        }

        var actual = File.ReadAllText(indexPath).ReplaceLineEndings("\n");
        var expected = LLMsRepositoryIndexWriter.BuildContent(targetRoot).ReplaceLineEndings("\n");
        return actual == expected
            ? []
            : [$"{LLMsRepositoryIndexWriter.RepositoryIndexFileName}: repository index is stale."];
    }

    [GeneratedRegex(@"-[a-z][a-z]/(?:index|semantic)-[a-z][a-z]\.md", RegexOptions.IgnoreCase)]
    private static partial Regex LanguageDirectoryRegex();

    [GeneratedRegex(@"\b(?:TODO|TBD)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PlaceholderRegex();

}
