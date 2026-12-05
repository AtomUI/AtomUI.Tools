using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.Knowledge.Versioning;
using static AtomUI.Tools.Agent.Docs.Render.DocumentPages;

namespace AtomUI.Tools.Agent.Docs.Render;

internal sealed partial class PageRenderer
{
    public IEnumerable<ProductPages> ProductPages()
    {
        if (!FactsOnly)
        {
            foreach (var guide in Bundle.Guides.Where(g => g.Kind == "setup"))
                yield return Guide(guide);
            foreach (var guide in Bundle.Guides.Where(g => g.Kind == "theming"))
                yield return Guide(guide);
            if (Bundle.Rules.Count > 0)
            {
                yield return new ProductPages("rules", "guide", model.Languages.Where(l =>
                    l == Bundle.Product.DefaultLanguage || Bundle.Rules.All(r => r.Statement.TryGet(l, out _))).Select(l =>
                {
                    var title = L(l, "Agent 规则", "Agent rules");
                    var sections = Bundle.Rules.OrderBy(r => r.Id, StringComparer.Ordinal).Select(r => (
                        new PageSection(r.Id, r.Id), Join($"**{L(l, "等级", "Level")}**: {r.Level}", Copy(r.Statement, l),
                            r.BadExample is null ? "" : $"**{L(l, "反例", "Bad example")}**\n\n{Fence(r.BadExample, "")}",
                            r.GoodExample is null ? "" : $"**{L(l, "正例", "Good example")}**\n\n{Fence(r.GoodExample, "")}"))).ToArray();
                    return new Page($"guides/rules-{l}.md", l, title, "", Header(title, "", l), sections);
                }).ToArray());
            }
            foreach (var guide in Bundle.Guides.Where(g => g.Kind == "migration").OrderByDescending(g => ProductVersion.Parse(g.Version!)))
                yield return Guide(guide);
        }

        var helpers = Bundle.Components.Where(c => c.Kind == "helper").OrderBy(c => c.Name, StringComparer.Ordinal).ToArray();
        if (helpers.Length > 0)
        {
            var sectionsTitle = Bundle.Product.DisplayName + " API";
            yield return new ProductPages("api", "api", model.Languages.Select(l =>
            {
                var path = $"api-{l}.md";
                var sections = helpers.Select(h =>
                {
                    var narrative = Narrative(h);
                    var localized = model.Text(h.LocalizedSummary, l, h.Summary ?? "", markFallback: true);
                    return (new PageSection("helper-" + Slug(h.Name), h.Name), Join(localized, Import(h, l, path),
                        Sub(L(l, "何时使用", "When to use"), Copy(narrative?.Usage, l)),
                        Sub(L(l, "附加属性", "Attached properties"), Properties(h.Properties.Where(p => p.Kind == "attached"), l, attached: true)),
                        Sub(L(l, "静态方法", "Static methods"), Methods(h.Methods.Where(m => m.Static), l)),
                        Sub(L(l, "示例", "Examples"), Examples(narrative?.Examples, l)),
                        Sub(L(l, "注意事项", "Pitfalls"), Copy(narrative?.Pitfalls, l))));
                }).ToArray();
                return new Page(path, l, sectionsTitle, "", Header(sectionsTitle, "", l), sections);
            }).ToArray());
        }

        if (Bundle.GlobalTokens.Count + Bundle.StandaloneControlTokens.Count + Bundle.ExternalTokenValues.Count > 0)
            yield return new ProductPages("tokens", "tokens", model.Languages.Select(Tokens).ToArray());
    }

    private ProductPages Guide(BundleGuide guide) => new(guide.Id, "guide", model.Languages.Where(l =>
        guide.Content.TryGet(l, out _) || l == Bundle.Product.DefaultLanguage).Select(l =>
    {
        var title = guide.Kind switch
        {
            "setup" => L(l, "安装与注册", "Setup"),
            "theming" => L(l, "主题定制", "Theming"),
            _ => L(l, "迁移 ", "Migration ") + guide.Version
        };
        var (intro, sections) = SplitGuide(Copy(guide.Content, l));
        var example = Examples(guide.Examples, l);
        if (example.Length > 0)
            sections = [.. sections, (new PageSection("examples", L(l, "示例", "Examples")), example)];
        return new Page($"guides/{guide.Id}-{l}.md", l, title, "", Header(title, "", l) + (intro.Trim().Length == 0 ? "" : "\n" + intro.Trim() + "\n"), sections);
    }).ToArray());

    private Page Semantic(ComponentKnowledge entry, string slug, string l)
    {
        var title = entry.Name + L(l, " 语义结构", " Semantic Structure");
        var sections = new List<(PageSection, string)>();
        Add(sections, "semantic-parts", "Semantic Parts", Parts(entry, l));
        if (entry.AbstractTemplate is { } template)
        {
            var nodes = new List<string>();
            Walk(template.Root, 0, nodes);
            Add(sections, "abstract-template", L(l, "抽象模板结构", "Abstract template"),
                Join(Code(template.Theme), string.Join('\n', nodes)));
        }
        if (entry.TemplateParts.Count > 0)
            Add(sections, "template-parts", L(l, "模板部件", "Template parts"),
                Join(L(l, "以下部件为内部可观察结构。定制请使用 Semantic Parts。", "These parts are internal-observable. Use Semantic Parts for customization."),
                    Table([L(l, "名称", "Name"), L(l, "类型", "Type"), L(l, "稳定性", "Stability")],
                        entry.TemplateParts.Select(p => new[] { Code(p.Name), Code(p.Type), p.Stability.Length == 0 ? "internal-observable" : p.Stability }))));
        return new Page($"controls/{slug}/semantic-{l}.md", l, title, "", Header(title, "", l), sections);

        void Walk(TemplateNodeKnowledge node, int depth, List<string> lines)
        {
            var text = Code(node.Type);
            if (node.Name is { } name)
                text += " " + Code(name) + " (" + (node.Stability ?? "internal-observable") + ")";
            if (node.Truncated)
                text += " " + L(l, "（已截断）", "(truncated)");
            lines.Add(new string(' ', depth * 2) + "- " + text);
            foreach (var child in node.Children)
                Walk(child, depth + 1, lines);
        }
    }

    private string Parts(ComponentKnowledge entry, string l) =>
        Table([L(l, "名称", "Name"), L(l, "选择器", "Selector"), L(l, "样式类型", "Style type"), L(l, "契约类型", "Contract type"),
            L(l, "基数", "Cardinality"), L(l, "定制", "Customization"), L(l, "跨根", "Cross root"),
            L(l, "运行时创建", "Runtime-created"), L(l, "说明", "Summary"), L(l, "版本", "Version")],
            entry.SemanticParts.Select(p => new[] { Code(p.Name), p.SelectorClass ?? "", p.StyleType ?? "", p.ContractType ?? "",
                p.Cardinality ?? "", p.Customization ?? "", p.CrossVisualRoot ? "✓" : "", p.RuntimeCreated ? "✓" : "",
                model.Text(p.LocalizedSummary, l, markFallback: true), Version(p.Since) }));

    private string Styling(ComponentKnowledge entry, string l)
    {
        var styling = Join(
            Sub(L(l, "伪类", "Pseudo-classes"), string.Join('\n', entry.PseudoClasses.Select(p =>
                $"- {Code(p.Name)} {model.Text(p.LocalizedSummary, l, p.Summary ?? "", markFallback: true)}"))),
            Sub("Semantic Parts", Parts(entry, l)),
            Sub(L(l, "组件 Token", "Control Tokens"), entry.ControlTokens is { } set ? TokenSet(set, l) : ""));
        return Join(styling, entry.SemanticParts.Count == 0 && entry.AbstractTemplate is null && entry.TemplateParts.Count == 0 ? "" :
            Sub(L(l, "定制边界", "Customization boundary"),
                Link(L(l, "语义结构", "Semantic structure"), $"./semantic-{l}.md")));
    }

    private Page Tokens(string l)
    {
        var title = Bundle.Product.DisplayName + " Design Tokens";
        var sections = new List<(PageSection, string)>();
        Add(sections, "global-tokens", L(l, "全局 Token", "Global Tokens"), Join(new[] { "Seed", "Map", "Alias" }.Select(layer =>
            Sub(layer, Table([.. TokenColumns(l), L(l, "版本", "Version")],
                Bundle.GlobalTokens.Where(t => t.Layer.Equals(layer, StringComparison.OrdinalIgnoreCase)).OrderBy(t => t.Name, StringComparer.Ordinal)
                .Select(t => new[] { Code(t.Name), Code(t.Type), model.Text(t.LocalizedSummary, l, t.Summary ?? "", markFallback: true) }
                    .Concat(VariantValues(t.Values)).Append(Version(t.Since)).ToArray())))).ToArray()));
        Add(sections, "token-sets", L(l, "独立 Token 集", "Standalone Token Sets"),
            Join(Bundle.StandaloneControlTokens.OrderBy(t => t.Id, StringComparer.Ordinal).Select(t => Sub(Short(t.Id), TokenSet(t, l))).ToArray()));
        Add(sections, "external-token-values", L(l, "为依赖产品提供的取值", "Values for Dependency Products"),
            Join(Bundle.ExternalTokenValues.OrderBy(t => t.TokenSet, StringComparer.Ordinal).Select(t =>
                Sub(External(t.TokenSet, t.Product, t.ProductVersion, t.Url), Table(["Token", .. VariantNames()],
                    t.Values.OrderBy(v => v.Token, StringComparer.Ordinal).Select(v => new[] { Code(v.Token) }.Concat(VariantValues(v.Values)).ToArray())))).ToArray()));
        return new Page($"tokens-{l}.md", l, title, "", Header(title, "", l), sections);
    }

    private string TokenSet(ControlTokensKnowledge set, string l) => Table(TokenColumns(l),
        set.Tokens.Select(t => new[] { Code(t.Name), Code(t.Type), model.Text(t.LocalizedSummary, l, t.Summary ?? "", markFallback: true) }
            .Concat(VariantValues(t.Values)).ToArray()));

    private string[] TokenColumns(string l) => ["Token", L(l, "类型", "Type"), L(l, "说明", "Summary"), .. VariantNames()];
    private IEnumerable<string> VariantNames() => Bundle.TokenVariants.Where(v => v.Featured)
        .Select(v => v.Dimensions.Count == 0 ? v.Id : string.Join(" · ", v.Dimensions.Select(d => d.Value)));
    private IEnumerable<string> VariantValues(List<TokenVariantValueKnowledge> values) =>
        Bundle.TokenVariants.Where(v => v.Featured).Select(v => values.FirstOrDefault(x => x.Variant == v.Id)?.Value ?? "");
}
