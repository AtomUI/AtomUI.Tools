namespace AtomUI.Tools.LLMsGenerator.Markdown;

/// <summary>H2 section of generated Markdown. <see cref="Content"/> is the trimmed body below the heading line.</summary>
public sealed record GeneratedSection(string Title, string Content);

/// <summary>Helpers for reading and composing generated LLMS Markdown.</summary>
public static class GeneratedMarkdown
{
    /// <summary>
    /// Splits <paramref name="content"/> into its H2 sections in order, using <see cref="MarkdownSectionParser"/>:
    /// text before the first H2 is ignored, headings inside fenced code blocks are not headings, and H3+ content
    /// stays inside its H2 section.
    /// </summary>
    public static IReadOnlyList<GeneratedSection> SplitH2(string content)
    {
        return MarkdownSectionParser.Parse(content, string.Empty)
                                    .Sections
                                    .Where(section => section.Level == 2)
                                    .Select(section => new GeneratedSection(section.Heading, section.Content.Trim()))
                                    .ToArray();
    }

    /// <summary>Escapes <c>[</c> and <c>]</c> so <paramref name="text"/> can be used as Markdown link text.</summary>
    public static string EscapeLinkText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Replace("[", @"\[", StringComparison.Ordinal)
                   .Replace("]", @"\]", StringComparison.Ordinal);
    }
}
