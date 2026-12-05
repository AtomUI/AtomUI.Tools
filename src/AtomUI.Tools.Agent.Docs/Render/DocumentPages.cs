using System.Text;
using System.Text.RegularExpressions;
using AtomUI.Tools.Agent.Knowledge;
using Markdig;
using Markdig.Syntax;

namespace AtomUI.Tools.Agent.Docs.Render;

internal sealed record PageSection(string Id, string Title);
internal sealed record Page(string Path, string Language, string Title, string Summary, string Header,
    IReadOnlyList<(PageSection Section, string Body)> Sections)
{
    public string Content => Header + string.Concat(Sections.Select(s => $"\n## {s.Section.Title}\n\n{s.Body.TrimEnd()}\n"));
}

internal sealed record EntryPages(ComponentKnowledge Entry, string Slug, string Category, BundleAssembly? Assembly,
    XmlnsKnowledge? Xmlns, IReadOnlyList<Page> Index, IReadOnlyList<Page> Semantic, string? Source);
internal sealed record ProductPages(string Id, string Kind, IReadOnlyList<Page> Pages);

internal sealed class DocumentPages
{
    public static readonly (string Id, string Cn, string En)[] Categories =
    [
        ("general", "通用", "General"), ("layout", "布局", "Layout"), ("navigation", "导航", "Navigation"),
        ("data-entry", "数据录入", "Data Entry"), ("data-display", "数据展示", "Data Display"), ("feedback", "反馈", "Feedback"),
        ("window", "窗口", "Window"), ("visualization", "可视化", "Visualization"), ("code", "代码", "Code"),
        ("ai", "AI 交互", "AI"), ("other", "其他", "Other")
    ];

    public BundleDocument Bundle { get; }
    public EntryPages[] Entries { get; }
    public ProductPages[] Product { get; }
    public string[] Languages { get; }

    public DocumentPages(BundleDocument bundle)
    {
        Bundle = bundle;
        Languages = bundle.Product.Languages.OrderBy(l => l == bundle.Product.DefaultLanguage ? 0 : 1).ToArray();
        if (Languages.Length == 0 || !Languages.Contains(bundle.Product.DefaultLanguage) ||
            Languages.Distinct().Count() != Languages.Length || Languages.Any(l => l is not ("cn" or "en")))
            throw new InvalidDataException($"'{bundle.Product.Id}' has invalid publication languages.");
        var renderer = new PageRenderer(this);
        renderer.ValidateItems();
        Entries = bundle.Components.Where(c => c.Kind is "control" or "service").Select(renderer.Entry)
            .OrderBy(e => Array.FindIndex(Categories, c => c.Id == e.Entry.Category))
            .ThenBy(e => e.Entry.Group ?? "", StringComparer.Ordinal)
            .ThenBy(e => e.Slug, StringComparer.Ordinal).ToArray();
        Product = renderer.ProductPages().ToArray();

        if (Entries.GroupBy(e => (e.Entry.Kind, e.Slug)).Any(g => g.Count() > 1) ||
            Product.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new InvalidDataException($"'{bundle.Product.Id}' has colliding page names.");
    }

    public string Text(LocalizedText? text, string language, string fallback = "", bool markFallback = false)
    {
        if (text is not null)
        {
            if (text.TryGet(language, out var value))
                return value;
            if (text.TryGet(Bundle.Product.DefaultLanguage, out var translated) || text.TryGet("en", out translated))
                return translated + (markFallback ? L(language, "（回退译文）", " (language fallback)") : "");
        }
        return fallback + (markFallback && fallback.Length > 0 && language != "en" ? "（英文原文）" : "");
    }

    public static string Slug(string text)
    {
        var name = Regex.Replace(text.Split('`')[0], "([A-Z]+)([A-Z][a-z])", "$1-$2");
        name = Regex.Replace(Regex.Replace(name, "([a-z0-9])([A-Z])", "$1-$2"), "[^A-Za-z0-9]+", "-");
        return name.Trim('-').ToLowerInvariant() is { Length: > 0 } value ? value :
            throw new InvalidDataException($"'{text}' cannot be used in a page path.");
    }

    public static string L(string language, string cn, string en) => language == "cn" ? cn : en;
    public static string Line(string text) => text.ReplaceLineEndings(" ").Trim();
    public static string Marker(string language) => L(language,
        "生成产物：由源文档生成，不要手工编辑。修改内容请回到控件文档、源码 public surface、Token 类型或生成数据、Gallery ShowCase 或源码结构。",
        "Generated file: produced from source documents, do not edit by hand. Change the control docs, public source surface, token types or generated data, Gallery ShowCase, or source structure instead.");

    public static string Header(string title, string summary, string language) =>
        $"# {Line(title)}\n\n" + (summary.Length == 0 ? "" : $"> {Line(summary)}\n\n") + Marker(language) + "\n";

    public static string Link(string text, string href) =>
        $"[{Line(text).Replace("\\", "\\\\").Replace("[", "\\[").Replace("]", "\\]")}]({href.Replace(" ", "%20").Replace("(", "%28").Replace(")", "%29")})";

    public static string Code(string text)
    {
        var fence = new string('`', LongestRun(text, '`') + 1);
        return text.StartsWith('`') || text.EndsWith('`') ? $"{fence} {text} {fence}" : $"{fence}{text}{fence}";
    }

    public static string Fence(string text, string language)
    {
        var fence = new string('`', Math.Max(3, LongestRun(text, '`') + 1));
        return $"{fence}{language}\n{text.TrimEnd('\r', '\n')}\n{fence}";
    }

    private static int LongestRun(string text, char character) =>
        Regex.Matches(text, Regex.Escape(character.ToString()) + "+").Select(m => m.Length).DefaultIfEmpty().Max();

    public static bool Portable(Uri url) => url.IsAbsoluteUri && url.Scheme is "http" or "https" &&
        !string.IsNullOrEmpty(url.Host) && string.IsNullOrEmpty(url.UserInfo) && !url.IsLoopback;

    public static string Relative(string path, string target)
    {
        var basePath = "https://render.invalid/" + path;
        var relative = new Uri(basePath).MakeRelativeUri(new Uri("https://render.invalid/" + target)).OriginalString;
        return relative.StartsWith("../", StringComparison.Ordinal) ? relative : "./" + relative;
    }

    public static string Table(string[] columns, IEnumerable<string[]> rows)
    {
        var output = new StringBuilder();
        foreach (var row in rows)
        {
            if (output.Length == 0)
            {
                Write(columns);
                Write(columns.Select(_ => "---"));
            }
            Write(row);
        }
        return output.ToString().TrimEnd();

        void Write(IEnumerable<string> cells) =>
            output.Append("| ").AppendJoin(" | ", cells.Select(c => c.Replace("|", "\\|").ReplaceLineEndings("<br>"))).Append(" |\n");
    }

    public static (string Intro, (PageSection Section, string Body)[] Sections) SplitGuide(string markdown)
    {
        var headings = Markdown.Parse(markdown).OfType<HeadingBlock>().Where(h => h.Level == 2).ToArray();
        var sections = headings.Select((h, i) =>
        {
            var title = string.Concat(h.Inline?.Select(x => x.ToString()) ?? []);
            var end = i + 1 == headings.Length ? markdown.Length : headings[i + 1].Span.Start;
            var id = Regex.Replace(title.ToLowerInvariant(), @"[^\p{L}\p{N}]+", "-").Trim('-');
            return (new PageSection(id.Length == 0 ? $"section-{i + 1}" : id, title), markdown[(h.Span.End + 1)..end].Trim());
        }).ToArray();
        if (sections.Select(s => s.Item1.Id).Distinct(StringComparer.Ordinal).Count() != sections.Length)
            throw new InvalidDataException("A guide contains colliding H2 section IDs.");
        return (headings.Length == 0 ? markdown : markdown[..headings[0].Span.Start], sections);
    }
}
