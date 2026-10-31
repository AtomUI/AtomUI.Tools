using System.Text;
using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Config;
using AtomUI.Tools.LLMsGenerator.Localization;
using AtomUI.Tools.LLMsGenerator.Markdown;
using AtomUI.Tools.LLMsGenerator.Reader;

namespace AtomUI.Tools.LLMsGenerator.Writers;

/// <summary>Writes the full, small and semantic aggregates of one language of a product version.</summary>
public static class LLMsAggregateWriter
{
    private static readonly string[] SmallSectionIds =
    [
        LLMsSectionIds.Overview,
        LLMsSectionIds.Package,
        LLMsSectionIds.Usage,
        LLMsSectionIds.Api
    ];

    public static string Write(
        LLMsAggregateKind kind,
        IReadOnlyList<ControlDocModel> models,
        IReadOnlyList<GeneratedLLMsFile> controlFiles,
        LLMsGeneratorConfig config,
        LLMsBuildInfo build,
        string language)
    {
        var copy = LLMsLanguages.Get(language);
        var product = ControlInventory.SanitizeProjectId(config.ProjectId);
        var version = build.Version.ToString();
        var versionRoot = LLMsPaths.VersionRoot(product, version);
        var filesByPath = controlFiles.ToDictionary(file => file.Path, file => file.Content, StringComparer.Ordinal);

        var builder = new StringBuilder();
        builder.AppendLine($"# {config.DisplayName} {version}");
        builder.AppendLine();
        builder.AppendLine("> " + config.Description[language]);
        builder.AppendLine();
        builder.AppendLine("> " + copy.GeneratedMarker);
        builder.AppendLine();

        foreach (var model in LLMsIndexWriter.GroupByCategory(models, config, language).SelectMany(group => group.Models))
        {
            var path = kind == LLMsAggregateKind.Semantic
                ? LLMsPaths.ControlSemantic(product, version, model.ControlName, language)
                : LLMsPaths.ControlIndex(product, version, model.ControlName, language);
            if (!filesByPath.TryGetValue(path, out var content))
            {
                throw new InvalidOperationException($"Aggregate source {path} was not generated.");
            }

            builder.AppendLine($"Source: {LLMsPaths.Relative(versionRoot, path)}");
            builder.AppendLine();
            builder.AppendLine(kind == LLMsAggregateKind.Small ? BuildSmallFragment(model, content, copy) : content.Trim());
            builder.AppendLine();
        }

        return builder.ToString().ReplaceLineEndings("\n").TrimEnd() + "\n";
    }

    private static string BuildSmallFragment(ControlDocModel model, string content, LLMsLanguage copy)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"# {model.DisplayName}");
        builder.AppendLine();
        builder.AppendLine("> " + model.Summary);
        foreach (var section in GeneratedMarkdown.SplitH2(content))
        {
            var sectionId = LLMsLanguages.SectionIdForTitle(copy, section.Title);
            if (sectionId is null || !SmallSectionIds.Contains(sectionId, StringComparer.Ordinal))
            {
                continue;
            }

            builder.AppendLine();
            builder.AppendLine($"## {section.Title}");
            builder.AppendLine();
            builder.AppendLine(section.Content);
        }

        return builder.ToString().Trim();
    }
}
