using System.Globalization;
using System.Text;
using AtomUI.Tools.LLMsGenerator.Localization;
using AtomUI.Tools.LLMsGenerator.Reader;

namespace AtomUI.Tools.LLMsGenerator.Writers;

public static class LLMsSemanticWriter
{
    public static string Write(ControlDocModel model)
    {
        var language = LLMsLanguages.Get(model.Language);
        var builder = new StringBuilder();
        builder.AppendLine("# " + string.Format(CultureInfo.InvariantCulture, language.SemanticTitleFormat, model.DisplayName));
        builder.AppendLine();
        builder.AppendLine("> " + language.GeneratedMarker);
        builder.AppendLine();
        foreach (var sectionId in LLMsSectionIds.SemanticOrder)
        {
            AppendSection(
                builder,
                language,
                LLMsSectionIds.SemanticTitles[sectionId],
                BuildSectionContent(sectionId, model, language));
        }

        return builder.ToString().ReplaceLineEndings("\n").TrimEnd() + "\n";
    }

    private static string BuildSectionContent(string sectionId, ControlDocModel model, LLMsLanguage language)
    {
        return sectionId switch
        {
            LLMsSectionIds.SemanticParts => model.SemanticPartsMarkdown,
            LLMsSectionIds.AbstractAxaml => BuildAbstractStructure(model, language),
            LLMsSectionIds.Composition => BuildCompositionModel(model, language),
            LLMsSectionIds.TemplateParts => model.TemplatePartsMarkdown,
            LLMsSectionIds.PseudoClasses => model.PseudoClassesMarkdown,
            LLMsSectionIds.StateFlow => model.StateSection,
            LLMsSectionIds.ThemeBoundaries => BuildThemeBoundarySection(model, language),
            LLMsSectionIds.Customization => BuildCustomizationSection(model, language),
            _ => throw new InvalidOperationException($"Unknown semantic section '{sectionId}'.")
        };
    }

    private static string BuildAbstractStructure(ControlDocModel model, LLMsLanguage language)
    {
        return string.IsNullOrWhiteSpace(model.AbstractAxamlStructureMarkdown)
            ? language.AbstractAxamlFallback
            : model.AbstractAxamlStructureMarkdown;
    }

    private static string BuildCompositionModel(ControlDocModel model, LLMsLanguage language)
    {
        return string.IsNullOrWhiteSpace(model.CompositionModelMarkdown)
            ? language.CompositionFallback
            : model.CompositionModelMarkdown;
    }

    private static string BuildThemeBoundarySection(ControlDocModel model, LLMsLanguage language)
    {
        return $"""
        {model.ThemeSection}

        {language.TokenBoundaryLabel}

        {model.TokenSourceDescription}
        """.Trim();
    }

    private static string BuildCustomizationSection(ControlDocModel model, LLMsLanguage language)
    {
        return $"""
        {model.CompatibilitySection}

        {language.InvariantsLabel}

        {model.ImplementationInvariantsSection}
        """.Trim();
    }

    private static void AppendSection(StringBuilder builder, LLMsLanguage language, string heading, string content)
    {
        builder.AppendLine($"## {heading}");
        builder.AppendLine();
        builder.AppendLine(string.IsNullOrWhiteSpace(content) ? language.EmptySectionText : content.Trim());
        builder.AppendLine();
    }
}
