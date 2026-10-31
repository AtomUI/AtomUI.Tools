using System.Globalization;
using System.Text;
using AtomUI.Tools.LLMsGenerator.Catalog;
using AtomUI.Tools.LLMsGenerator.Config;
using AtomUI.Tools.LLMsGenerator.Localization;
using AtomUI.Tools.LLMsGenerator.Markdown;
using AtomUI.Tools.LLMsGenerator.Reader;

namespace AtomUI.Tools.LLMsGenerator.Writers;

public sealed record LLMsCategoryGroup(string CategoryId, IReadOnlyList<ControlDocModel> Models);

/// <summary>Writes the standard llms.txt version index (<c>&lt;Product&gt;/&lt;version&gt;/llms[-lang].txt</c>).</summary>
public static class LLMsIndexWriter
{
    public static string Write(
        IReadOnlyList<ControlDocModel> models,
        LLMsGeneratorConfig config,
        LLMsBuildInfo build,
        string language)
    {
        var copy = LLMsLanguages.Get(language);
        var product = ControlInventory.SanitizeProjectId(config.ProjectId);
        var version = build.Version.ToString();
        var versionRoot = LLMsPaths.VersionRoot(product, version);
        var groups = GroupByCategory(models, config, language);

        var builder = new StringBuilder();
        builder.AppendLine($"# {config.DisplayName} {version}");
        builder.AppendLine();
        builder.AppendLine("> " + config.Description[language]);
        builder.AppendLine();
        builder.AppendLine(copy.GeneratedMarker);
        builder.AppendLine();
        AppendOtherLanguages(builder, config, copy, product, version, versionRoot);

        AppendHeading(builder, copy.DocsSectionTitle);
        AppendLink(builder, copy.FullDocsLink, Link(versionRoot, LLMsPaths.Aggregate(product, version, LLMsAggregateKind.Full, language)), copy.FullDocsNote);
        AppendLink(builder, copy.SmallDocsLink, Link(versionRoot, LLMsPaths.Aggregate(product, version, LLMsAggregateKind.Small, language)), copy.SmallDocsNote);
        builder.AppendLine();

        foreach (var group in groups)
        {
            AppendHeading(builder, config.GetCategoryTitle(group.CategoryId, language));
            foreach (var model in group.Models)
            {
                var path = LLMsPaths.ControlIndex(product, version, model.ControlName, language);
                AppendLink(builder, model.DisplayName, Link(versionRoot, path), model.Summary);
            }

            builder.AppendLine();
        }

        AppendHeading(builder, "Optional");
        foreach (var model in groups.SelectMany(group => group.Models))
        {
            var text = string.Format(CultureInfo.InvariantCulture, copy.SemanticDocLinkFormat, model.DisplayName);
            var path = LLMsPaths.ControlSemantic(product, version, model.ControlName, language);
            AppendLink(builder, text, Link(versionRoot, path), copy.SemanticDocNote);
        }

        AppendLink(
            builder,
            copy.SemanticAggregateLink,
            Link(versionRoot, LLMsPaths.Aggregate(product, version, LLMsAggregateKind.Semantic, language)),
            copy.SemanticAggregateNote);
        foreach (var relatedDoc in config.RelatedDocs)
        {
            AppendLink(builder, relatedDoc[0], relatedDoc[1], note: null);
        }

        return builder.ToString().ReplaceLineEndings("\n").TrimEnd() + "\n";
    }

    /// <summary>
    /// Controls that have <paramref name="language"/>, grouped by category in configured category order
    /// (undeclared categories follow in ordinal order) and by control directory name within a category.
    /// Categories without controls are omitted. Aggregates use the same order.
    /// </summary>
    public static IReadOnlyList<LLMsCategoryGroup> GroupByCategory(
        IReadOnlyList<ControlDocModel> models,
        LLMsGeneratorConfig config,
        string language)
    {
        var byCategory = models.Where(model => string.Equals(model.Language, language, StringComparison.Ordinal))
                               .GroupBy(model => model.Category, StringComparer.Ordinal)
                               .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        var declared = config.ControlSets
                             .SelectMany(controlSet => controlSet.Categories)
                             .Select(category => category.Id)
                             .Distinct(StringComparer.Ordinal)
                             .ToArray();
        var order = declared.Concat(byCategory.Keys
                                              .Where(id => !declared.Contains(id, StringComparer.Ordinal))
                                              .Order(StringComparer.Ordinal));

        var groups = new List<LLMsCategoryGroup>();
        foreach (var categoryId in order)
        {
            if (byCategory.TryGetValue(categoryId, out var categoryModels))
            {
                groups.Add(new LLMsCategoryGroup(
                    categoryId,
                    categoryModels.OrderBy(model => model.ControlName, StringComparer.Ordinal).ToArray()));
            }
        }

        return groups;
    }

    private static void AppendOtherLanguages(
        StringBuilder builder,
        LLMsGeneratorConfig config,
        LLMsLanguage copy,
        string product,
        string version,
        string versionRoot)
    {
        var links = config.Languages
                          .Where(other => !string.Equals(other, copy.Code, StringComparison.Ordinal))
                          .Select(other =>
                          {
                              var path = LLMsPaths.VersionIndex(product, version, other, config.DefaultLanguage);
                              var text = GeneratedMarkdown.EscapeLinkText(LLMsLanguages.Get(other).LanguageDisplayName);
                              return $"[{text}]({Link(versionRoot, path)})";
                          })
                          .ToArray();
        if (links.Length == 0)
        {
            return;
        }

        builder.AppendLine(copy.OtherLanguagesLabel + copy.LabelSeparator + string.Join(" · ", links));
        builder.AppendLine();
    }

    private static void AppendHeading(StringBuilder builder, string title)
    {
        builder.AppendLine($"## {title}");
        builder.AppendLine();
    }

    private static void AppendLink(StringBuilder builder, string text, string url, string? note)
    {
        var line = $"- [{GeneratedMarkdown.EscapeLinkText(text)}]({url})";
        builder.AppendLine(string.IsNullOrWhiteSpace(note) ? line : $"{line}: {note}");
    }

    private static string Link(string versionRoot, string path)
    {
        return LLMsPaths.Relative(versionRoot, path);
    }
}
