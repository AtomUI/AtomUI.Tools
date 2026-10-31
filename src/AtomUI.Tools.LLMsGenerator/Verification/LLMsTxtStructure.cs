using System.Text.RegularExpressions;

namespace AtomUI.Tools.LLMsGenerator.Verification;

/// <summary>
/// Structure rules of llms.txt / llms-&lt;lang&gt;.txt (see docs/reference/llms/repository-layout.md, "llms.txt 格式").
/// </summary>
public static partial class LLMsTxtStructure
{
    private const string OptionalHeading = "Optional";

    /// <summary>Whether <paramref name="path"/> names an index file (llms.txt or llms-&lt;lang&gt;.txt) the rules apply to.</summary>
    public static bool IsIndexFile(string path)
    {
        var name = path[(path.LastIndexOf('/') + 1)..];
        return IndexFileNameRegex().IsMatch(name);
    }

    public static IReadOnlyList<string> Validate(string path, string content)
    {
        var prefix = $"{path}: llms.txt structure: ";
        var diagnostics = new List<string>();
        var lines = content.ReplaceLineEndings("\n").Split('\n');

        if (!IsHeading(lines[0], 1))
        {
            diagnostics.Add($"{prefix}first line must be the H1 title.");
        }

        var h1Count = lines.Count(line => IsHeading(line, 1));
        if (h1Count > 1)
        {
            diagnostics.Add($"{prefix}only one H1 is allowed.");
        }

        var firstBlock = lines.Skip(1).FirstOrDefault(line => line.Length > 0 && line.Trim().Length > 0);
        if (firstBlock is null || !firstBlock.StartsWith('>'))
        {
            diagnostics.Add($"{prefix}the H1 must be followed by a blockquote summary.");
        }

        var h2Titles = new List<string>();
        string? currentSection = null;
        foreach (var line in lines)
        {
            if (DeepHeadingRegex().IsMatch(line))
            {
                diagnostics.Add($"{prefix}H3 and deeper headings are not allowed ({line.Trim()}).");
            }
            else if (IsHeading(line, 2))
            {
                currentSection = line[3..].Trim();
                h2Titles.Add(currentSection);
            }
            else if (currentSection is not null &&
                     line.Trim().Length > 0 &&
                     !ReferenceLinkRegex().IsMatch(line))
            {
                diagnostics.Add($"{prefix}section '{currentSection}' must be a link list of '- [title](url): description' items ({line.Trim()}).");
            }
        }

        var optionalIndex = h2Titles.IndexOf(OptionalHeading);
        if (optionalIndex >= 0 && optionalIndex != h2Titles.Count - 1)
        {
            diagnostics.Add($"{prefix}'## {OptionalHeading}' must be the last H2 section.");
        }

        return diagnostics;
    }

    private static bool IsHeading(string line, int level)
    {
        return line.StartsWith(new string('#', level) + " ", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"^llms(?:-[a-z]+)?\.txt$", RegexOptions.CultureInvariant)]
    private static partial Regex IndexFileNameRegex();

    [GeneratedRegex(@"^#{3,}(?:\s|$)", RegexOptions.CultureInvariant)]
    private static partial Regex DeepHeadingRegex();

    // The title accepts backslash-escaped characters, so '\[' and '\]' are ordinary title characters.
    [GeneratedRegex(@"^-\s*\[(?<title>(?:\\.|[^\]\\])+)\]\((?<url>[^\)]+)\)(?::\s*(?<desc>.*))?$", RegexOptions.CultureInvariant)]
    internal static partial Regex ReferenceLinkRegex();
}
