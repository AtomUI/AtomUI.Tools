using System.Globalization;
using System.Text;
using AtomUI.Tools.LLMsGenerator.Localization;
using AtomUI.Tools.LLMsGenerator.Reader;

namespace AtomUI.Tools.LLMsGenerator.Writers;

public static class LLMsControlWriter
{
    public static string Write(ControlDocModel model)
    {
        var language = LLMsLanguages.Get(model.Language);
        var builder = new StringBuilder();
        builder.AppendLine($"# {model.DisplayName}");
        builder.AppendLine();
        builder.AppendLine("> " + language.GeneratedMarker);
        builder.AppendLine();
        foreach (var sectionId in LLMsSectionIds.IndexOrder)
        {
            var title = language.IndexSectionTitles[sectionId];
            if (sectionId == LLMsSectionIds.Package)
            {
                AppendPackageSection(builder, model, language, title);
                continue;
            }

            AppendSection(builder, language, title, BuildSectionContent(sectionId, model, language));
        }

        return Normalize(builder.ToString());
    }

    private static string BuildSectionContent(string sectionId, ControlDocModel model, LLMsLanguage language)
    {
        return sectionId switch
        {
            LLMsSectionIds.Overview => StripMetadataTable(model.OverviewSection),
            LLMsSectionIds.Usage => BuildUsageSection(model),
            LLMsSectionIds.Api => model.ApiSection,
            LLMsSectionIds.Events => BuildEventsSection(model, language),
            LLMsSectionIds.Examples => BuildExamplesSection(model, language),
            LLMsSectionIds.State => model.StateSection,
            LLMsSectionIds.Theme => BuildTokenSection(model, language),
            LLMsSectionIds.Aot => model.ImplementationAotSection,
            LLMsSectionIds.Source => model.SourceIndex,
            LLMsSectionIds.Related => BuildRelatedDocsSection(model, language),
            _ => throw new InvalidOperationException($"Unknown index section '{sectionId}'.")
        };
    }

    private static void AppendPackageSection(StringBuilder builder, ControlDocModel model, LLMsLanguage language, string title)
    {
        builder.AppendLine($"## {title}");
        builder.AppendLine();
        builder.AppendLine($"| {language.PackageItemHeader} | {language.PackageValueHeader} |");
        builder.AppendLine("| --- | --- |");
        builder.AppendLine($"| {language.NuGetPackageLabel} | `{model.PackageName}` |");
        builder.AppendLine($"| {language.DotNetNamespaceLabel} | `{model.DotNetNamespace}` |");
        builder.AppendLine($"| {language.AxamlNamespaceLabel} | `{model.AxamlNamespace}` |");
        builder.AppendLine($"| {language.GalleryPageLabel} | `{model.GalleryPath}` |");
        builder.AppendLine($"| {language.StatusLabel} | {model.Status} |");
        builder.AppendLine();
    }

    private static string BuildUsageSection(ControlDocModel model)
    {
        var scenarioIndex = model.OverviewSection.IndexOf("典型使用场景", StringComparison.Ordinal);
        if (scenarioIndex >= 0)
        {
            return model.OverviewSection[scenarioIndex..].Trim();
        }

        return model.DesignLanguageSection;
    }

    private static string BuildEventsSection(ControlDocModel model, LLMsLanguage language)
    {
        var lines = model.ApiSection.Split('\n')
                         .Where(line => line.Contains("事件", StringComparison.Ordinal) ||
                                        line.Contains("命令", StringComparison.Ordinal) ||
                                        line.Contains("event", StringComparison.OrdinalIgnoreCase))
                         .ToArray();
        if (lines.Length == 0)
        {
            return string.Format(CultureInfo.InvariantCulture, language.EventsFallbackFormat, model.DisplayName);
        }

        return string.Join('\n', lines);
    }

    private static string BuildExamplesSection(ControlDocModel model, LLMsLanguage language)
    {
        return $"""
        {language.ExamplesIntro}

        {model.GalleryExamplesMarkdown}
        """.Trim();
    }

    private static string BuildTokenSection(ControlDocModel model, LLMsLanguage language)
    {
        return $"""
        {model.ThemeSection}

        {language.TokenSourceLabel}

        {model.TokenSourceDescription}
        """.Trim();
    }

    private static string BuildRelatedDocsSection(ControlDocModel model, LLMsLanguage language)
    {
        var lines = new List<string>
        {
            Format(language.SourceOverviewLinkFormat, model.SourceOverviewRelativePath),
            Format(language.SourceImplementationLinkFormat, model.SourceImplementationRelativePath),
            Format(language.SourceChangelogLinkFormat, model.SourceChangelogRelativePath)
        };

        if (model.SourceTokenRelativePath is not null)
        {
            lines.Insert(2, Format(language.SourceTokenLinkFormat, model.SourceTokenRelativePath));
        }

        if (model.SourceSemanticPartRelativePath is not null)
        {
            lines.Insert(2, Format(language.SourceSemanticPartLinkFormat, model.SourceSemanticPartRelativePath));
        }

        lines.Add(Format(language.SemanticDocLineFormat, model.Language));
        return string.Join('\n', lines);
    }

    private static string Format(string format, string value)
    {
        return string.Format(CultureInfo.InvariantCulture, format, value);
    }

    private static void AppendSection(StringBuilder builder, LLMsLanguage language, string heading, string content)
    {
        builder.AppendLine($"## {heading}");
        builder.AppendLine();
        builder.AppendLine(string.IsNullOrWhiteSpace(content) ? language.EmptySectionText : content.Trim());
        builder.AppendLine();
    }

    private static string StripMetadataTable(string content)
    {
        var lines = content.ReplaceLineEndings("\n").Split('\n');
        var result = new List<string>();
        var skippingTable = false;
        var skippedAny = false;

        foreach (var line in lines)
        {
            if (!skippedAny && line.TrimStart().StartsWith('|'))
            {
                skippingTable = true;
                skippedAny = true;
                continue;
            }

            if (skippingTable && line.TrimStart().StartsWith('|'))
            {
                continue;
            }

            skippingTable = false;
            result.Add(line);
        }

        return string.Join('\n', result).Trim();
    }

    private static string Normalize(string content)
    {
        return content.ReplaceLineEndings("\n").TrimEnd() + "\n";
    }
}
