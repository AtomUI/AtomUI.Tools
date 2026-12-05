using System.Text.RegularExpressions;
using AtomUI.Tools.Agent.Knowledge.Versioning;
using AtomUI.Tools.Agent.Docs.Publish;
using static AtomUI.Tools.Agent.Docs.Render.DocumentPages;

namespace AtomUI.Tools.Agent.Docs.Render;

internal static class IndexRenderer
{
    public static string IndexPath(string language, string defaultLanguage) =>
        language == defaultLanguage ? "llms.txt" : $"llms-{language}.txt";

    public static string VersionIndex(DocumentPages model, string language)
    {
        var product = model.Bundle.Product;
        var sections = new List<string>();
        var docs = new List<string>
        {
            Item(L(language, "全量文档", "Full docs"), $"./llms-full-{language}.txt", L(language, "全部控件的完整文档", "Complete documentation")),
            Item(L(language, "精简文档", "Small docs"), $"./llms-small-{language}.txt", L(language, "概述、引入与 API", "Overview, imports and API"))
        };
        docs.AddRange(model.Product.SelectMany(p => p.Pages.Where(page => page.Language == language))
            .Select(page => Item(page.Title, "./" + page.Path)));
        sections.Add(Section("Docs", docs));
        foreach (var category in model.Entries.GroupBy(e => e.Category))
        {
            var entries = category.SelectMany(e => e.Index.Where(page => page.Language == language)).ToArray();
            if (entries.Length > 0)
                sections.Add(Section(CategoryTitle(model, category.First(), language), entries.Select(p => Item(p.Title, "./" + p.Path, p.Summary))));
        }

        var optional = model.Entries.SelectMany(c => c.Semantic.Where(p => p.Language == language))
            .Select(page => Item(page.Title, "./" + page.Path)).ToList();
        optional.Add(Item(L(language, "语义聚合", "Semantic aggregate"), $"./llms-semantic-{language}.md"));
        foreach (var link in product.RelatedDocs)
        {
            if (!Uri.TryCreate(link.Url, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https") ||
                string.IsNullOrEmpty(url.Host) || !string.IsNullOrEmpty(url.UserInfo))
                throw new InvalidDataException($"Invalid relatedDocs URL '{link.Url}' for '{product.Id}'.");
            optional.Add(Item(link.Title, url.AbsoluteUri));
        }
        sections.Add(Section("Optional", optional));
        var others = model.Languages.Where(l => l != language).Select(l => Link(L(l, "中文", "English"), "./" + IndexPath(l, product.DefaultLanguage))).ToArray();
        return Header($"{product.DisplayName} {model.Bundle.Provenance.Version}", model.Text(product.Description, language), language) +
            (others.Length == 0 ? "" : $"\n{L(language, "其他语言：", "Other languages: ")}{string.Join(", ", others)}\n") +
            "\n" + string.Join("\n", sections);
    }

    public static string Aggregate(DocumentPages model, string language, string kind)
    {
        var entries = model.Entries.SelectMany(e => (kind == "semantic" ? e.Semantic : e.Index).Where(p => p.Language == language));
        var guides = model.Product.Where(p => p.Id == "rules" || kind == "full" && p.Id == "setup")
            .SelectMany(p => p.Pages.Where(page => page.Language == language));
        var pages = kind == "semantic" ? entries : guides.Concat(entries);
        if (kind == "full")
            pages = pages.Concat(model.Product.Where(p => p.Kind is "api" or "tokens").SelectMany(p => p.Pages.Where(page => page.Language == language)));
        var product = model.Bundle.Product;
        return Header($"{product.DisplayName} {model.Bundle.Provenance.Version}", model.Text(product.Description, language), language) +
            string.Concat(pages.Select(p => $"\nSource: ./{p.Path}\n\n" +
                (kind == "small" && !p.Path.StartsWith("guides/", StringComparison.Ordinal)
                    ? (p with { Sections = p.Sections.Where(s => s.Section.Id is "usage" or "import" or "api").ToArray() }).Content
                    : p.Content)));
    }

    public static string CategoryTitle(DocumentPages model, EntryPages entry, string l)
    {
        var category = Categories.Single(c => c.Id == entry.Entry.Category);
        var title = L(l, category.Cn, category.En);
        return entry.Entry.Group is { } id ? $"{title} · {model.Text(model.Bundle.Product.Groups.Single(g => g.Id == id).Titles, l)}" : title;
    }

    public static string ProductIndex(string displayName, string language, ProductVersion latest, string latestIndex,
        IEnumerable<ProductVersion> history)
    {
        var lines = latestIndex.TrimEnd('\n').Split('\n');
        if (lines[0] != $"# {displayName} {latest}")
            throw new InvalidDataException($"Latest index does not identify '{displayName} {latest}'.");
        var output = new List<string> { $"# {displayName}" };
        foreach (var line in lines.Skip(1))
        {
            if (line == Marker(language))
            {
                output.Add(line);
                output.Add("");
                output.Add(L(language, $"当前版本：{Code(latest.ToString())}", $"Current version: {Code(latest.ToString())}"));
                continue;
            }

            output.Add(line.StartsWith("- [", StringComparison.Ordinal)
                ? Regex.Replace(line, @"\]\(\./", $"](./{latest}/") : line);
        }

        var rest = PublicationVersions.SelectHistory(history, latest);
        if (rest.Count > 0 && !output.Contains("## Optional"))
            output.AddRange(["", "## Optional", ""]);
        output.AddRange(rest.Select(v => Item($"{displayName} {v}", $"./{v}/llms.txt")));
        return string.Join('\n', output).TrimEnd() + "\n";
    }

    public static string RootIndex(IEnumerable<(string Id, string Name, string Description)> products) =>
        Header("AtomUI Agent Docs", "AtomUI 生态各产品面向 LLM 的文档索引。", "cn") + "\n" +
        Section("Products", products.Select(p => Item(p.Name, $"./{p.Id}/llms.txt", p.Description)));

    private static string Section(string title, IEnumerable<string> lines) => $"## {title}\n\n{string.Join('\n', lines)}\n";
    private static string Item(string title, string href, string summary = "") =>
        "- " + Link(title, href) + (summary.Length == 0 ? "" : ": " + Line(summary));
}
