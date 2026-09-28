using System.Text;
using AtomUI.Tools.LLMsGenerator.Config;
using AtomUI.Tools.LLMsGenerator.Reader;

namespace AtomUI.Tools.LLMsGenerator.Writers;

public static class LLMsIndexWriter
{
    public static string Write(IReadOnlyList<ControlDocModel> models, LLMsGeneratorConfig config)
    {
        var language = config.DefaultLanguage;
        var languageLabel = language.ToUpperInvariant();
        var builder = new StringBuilder();
        builder.AppendLine($"# {config.DisplayName} LLMS");
        builder.AppendLine();
        builder.AppendLine(LLMsWriterConstants.GeneratedMarker);
        builder.AppendLine();
        builder.AppendLine("## Navigation links");
        builder.AppendLine();
        builder.AppendLine($"- [Full {languageLabel}](./llms-full-{language}.txt)");
        builder.AppendLine($"- [Semantic {languageLabel}](./llms-semantic-{language}.md)");
        foreach (var relatedDoc in config.RelatedDocs)
        {
            builder.AppendLine($"- [{relatedDoc[0]}]({relatedDoc[1]})");
        }

        builder.AppendLine();
        builder.AppendLine($"## Control Docs ({languageLabel})");
        builder.AppendLine();
        AppendControlLinks(builder, models, $"index-{language}.md");
        builder.AppendLine();
        builder.AppendLine($"## Semantic ({languageLabel})");
        builder.AppendLine();
        AppendControlLinks(builder, models, $"semantic-{language}.md");
        builder.AppendLine();
        builder.AppendLine("## Source Docs");
        builder.AppendLine();
        foreach (var model in models)
        {
            builder.AppendLine($"- {model.DisplayName}: `{model.SourceOverviewRelativePath}`");
        }

        return builder.ToString().ReplaceLineEndings("\n").TrimEnd() + "\n";
    }

    private static void AppendControlLinks(StringBuilder builder, IReadOnlyList<ControlDocModel> models, string fileName)
    {
        foreach (var group in models.GroupBy(model => model.Category))
        {
            builder.AppendLine($"### {group.Key}");
            builder.AppendLine();
            foreach (var model in group)
            {
                builder.AppendLine($"- [{model.DisplayName}](./controls/{model.ControlName}/{fileName})");
            }

            builder.AppendLine();
        }
    }
}
