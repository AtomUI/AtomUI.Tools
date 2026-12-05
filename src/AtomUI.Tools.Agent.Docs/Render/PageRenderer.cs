using System.Text.RegularExpressions;
using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.Knowledge.Versioning;
using static AtomUI.Tools.Agent.Docs.Render.DocumentPages;

namespace AtomUI.Tools.Agent.Docs.Render;

internal sealed partial class PageRenderer(DocumentPages model)
{
    private BundleDocument Bundle => model.Bundle;
    private bool FactsOnly => Bundle.Provenance.ConformanceLevel == "L1";

    public EntryPages Entry(ComponentKnowledge entry)
    {
        var slug = Slug(entry.Name);
        var assembly = Bundle.Assemblies.SingleOrDefault(a => a.Name == entry.Assembly);
        var xmlns = assembly?.Xmlns.FirstOrDefault(x => x.ClrNamespaces.Contains(entry.Namespace));
        var category = DocumentPages.Categories.FirstOrDefault(c => c.Id == entry.Category);
        if (category.Id is null || entry.Group is { } group && !Bundle.Product.Groups.Any(g => g.Id == group))
            throw new InvalidDataException($"'{entry.Id}' uses an unregistered category or group.");

        var languages = model.Languages.Where(language => language == Bundle.Product.DefaultLanguage ||
            entry.LocalizedSummary?.TryGet(language, out _) == true).ToArray();
        return new EntryPages(entry, slug, entry.Group is null ? entry.Category : entry.Category + "-" + entry.Group,
            assembly, xmlns, languages.Select(Overview).ToArray(),
            entry.Kind == "control" ? languages.Select(l => Semantic(entry, slug, l)).ToArray() : [],
            FactsOnly ? null : Narrative(entry)?.Source);

        Page Overview(string language)
        {
            var directory = entry.Kind == "control" ? "controls" : "services";
            var path = $"{directory}/{slug}/index-{language}.md";
            var summary = model.Text(entry.LocalizedSummary, language, entry.Summary ?? "", markFallback: true);
            var narrative = Narrative(entry);
            var sections = new List<(PageSection, string)>();
            Add(sections, "usage", L(language, "何时使用", "When to use"), Copy(narrative?.Usage, language));
            var alternatives = narrative?.Alternatives.Select(a => $"- {Reference(a.Component, language, path)} — {Copy(a.When, language)}") ?? [];
            Add(sections, "not-usage", L(language, "何时不用", "When not to use"),
                Join(Copy(narrative?.NotUsage, language), string.Join('\n', alternatives)));
            Add(sections, "import", L(language, "引入", "Import"), Import(entry, language, path));
            Add(sections, "examples", L(language, "示例", "Examples"), Examples(narrative?.Examples, language));
            var items = Bundle.Components.Where(c => c.Kind == "item" && Owner(c) == entry.Id).ToArray();
            Add(sections, "api", "API", Join(Api(entry, language, path),
                Join(items.Select(i => $"### {i.Name}\n\n{Api(i, language, path)}").ToArray())));
            Add(sections, "enums", L(language, "枚举", "Enums"), Enums(entry, items, language));
            if (entry.Kind == "control")
                Add(sections, "styling", L(language, "主题与样式", "Theming and Styling"), Styling(entry, language));
            Add(sections, "composition", L(language, "组合方式", "Composition"), Copy(narrative?.Composition, language));
            Add(sections, "pitfalls", L(language, "注意事项", "Pitfalls"), Join(Copy(narrative?.Pitfalls, language),
                string.Join('\n', narrative?.Rules.Select(r => $"- {Reference(r, language, path)}") ?? [])));
            Add(sections, "versions", L(language, "版本", "Versions"), Versions(entry, language, path));
            AddExtensions(entry, sections, language, path);
            return new Page(path, language, entry.Name, summary, Header(entry.Name, summary, language), sections);
        }
    }

    public void ValidateItems()
    {
        foreach (var item in Bundle.Components.Where(c => c.Kind == "item"))
        {
            if (Owner(item) is null)
                throw new InvalidDataException($"Cannot uniquely assign item '{item.Id}' to an exported control.");
        }
    }

    private string? Owner(ComponentKnowledge item)
    {
        var parents = Bundle.Components.Where(c => c.Kind == "control" &&
            (item.NarrativeOf == c.Id || c.ItemData.Any(d => Bare(d.DataType) == item.Id || d.Implementations.Any(i => Bare(i) == item.Id))))
            .Select(c => c.Id).ToArray();
        if (parents.Length > 1)
            throw new InvalidDataException($"Item '{item.Id}' has more than one exported owner.");
        return parents.SingleOrDefault();
    }

    private ComponentNarrativeKnowledge? Narrative(ComponentKnowledge component) => FactsOnly ? null :
        component.Narrative ?? Bundle.Components.FirstOrDefault(c => c.Id == component.NarrativeOf)?.Narrative;

    private string Import(ComponentKnowledge entry, string language, string path)
    {
        var assembly = Bundle.Assemblies.FirstOrDefault(a => a.Name == entry.Assembly);
        var xmlns = assembly?.Xmlns.Where(x => x.ClrNamespaces.Contains(entry.Namespace)) ?? [];
        var setup = Bundle.Guides.FirstOrDefault(g => g.Id == "setup");
        var lines = new List<string>();
        if (assembly?.PackageId is { } pkg)
            lines.Add($"- {L(language, "NuGet 包", "NuGet package")}: {Code(pkg)}");
        lines.Add($"- C#: {Code(entry.Namespace)}");
        lines.AddRange(xmlns.Select(x => $"- AXAML: {Code(x.Uri)}" + (x.Prefix is null ? "" : $" ({Code(x.Prefix)})")));
        if (entry.NameConflicts.Count > 0)
            lines.Add($"- {L(language, "同名类型", "Name conflicts")}: {string.Join(", ", entry.NameConflicts.Select(Code))}");
        if (setup is not null)
            lines.Add($"- {Link(L(language, "安装与注册", "Setup and registration"), Relative(path, GuidePath(setup.Id, setup.Content, language)))}");
        return string.Join('\n', lines);
    }

    private string Api(ComponentKnowledge entry, string language, string path)
    {
        var properties = entry.Properties.Where(p => Bare(p.DeclaredBy) == entry.Id);
        var events = entry.Events.Where(e => Bare(e.DeclaredBy) == entry.Id);
        var methods = entry.Methods.Where(m => Bare(m.DeclaredBy) == entry.Id);
        var inherited = entry.Properties.Select(p => (p.DeclaredBy, p.Name)).Concat(entry.Events.Select(e => (e.DeclaredBy, e.Name)))
            .Concat(entry.Methods.Select(m => (m.DeclaredBy, m.Name))).Where(p => Bare(p.DeclaredBy) != entry.Id)
            .GroupBy(m => m.DeclaredBy, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal);
        var data = entry.ItemData.Select(i => $"- {Code(i.ItemsProperty)}: {Reference(i.DataType, language, path)}"
            + (i.Implementations.Count == 0 ? "" : $" ({string.Join(", ", i.Implementations.Select(t => Reference(t, language, path)))})"));
        var dataTypes = entry.ItemData.SelectMany(i => i.Implementations.Prepend(i.DataType)).Select(Bare).ToHashSet(StringComparer.Ordinal);
        var dataMembers = Bundle.DataTypes.Where(d => dataTypes.Contains(d.Id)).Select(d =>
            Join("**" + Code(d.Name) + "**", Properties(d.Properties, language)));
        return Join(
            Sub(L(language, "静态成员", "Static members"), entry.Kind == "service" ? Methods(methods.Where(m => m.Static), language) : ""),
            Sub(L(language, "属性", "Properties"), Properties(properties, language)),
            Sub(L(language, "事件", "Events"), Table([L(language, "事件", "Event"), L(language, "参数", "Arguments"),
                L(language, "可取消", "Cancelable"), L(language, "说明", "Summary")],
                events.Select(e => new[] { Code(e.Name), Code(Short(e.ArgsType)), e.Cancelable ? L(language, "是", "Yes") : L(language, "否", "No"),
                    model.Text(e.LocalizedSummary, language, e.Summary ?? "", markFallback: true) }))),
            Sub(L(language, "方法", "Methods"), Methods(methods.Where(m => entry.Kind != "service" || !m.Static), language)),
            Sub(L(language, "数据契约", "Data contracts"), Join(string.Join('\n', data), Join(dataMembers.ToArray()))),
            Sub(L(language, "继承成员", "Inherited members"), string.Join('\n', inherited.Select(g =>
                $"- {L(language, "继承自", "Inherited from")} {Reference(g.Key, language, path)}: {string.Join(", ", g.Select(m => Code(m.Name)).Distinct())}"))));
    }

    private string Properties(IEnumerable<PropertyKnowledge> properties, string language, bool attached = false)
    {
        var columns = new List<string> { L(language, "属性", "Property"), L(language, "类型", "Type"), L(language, "默认值", "Default") };
        if (attached)
            columns.Add(L(language, "适用于", "Applies to"));
        columns.AddRange([L(language, "说明", "Summary"), L(language, "版本", "Version")]);
        return Table(columns.ToArray(), properties.Select(p =>
        {
            var cells = new List<string> { Code(p.Name), Code(Short(p.Type)), string.Join("<br>", p.Defaults.Select(d =>
                d.Source == "theme" ? $"{L(language, "主题", "Theme")}: {d.Condition switch { null => "", var cond => cond + " → " }}{d.TokenRef ?? d.Value ?? ""}" : d.Value ?? "")) };
            if (attached)
                cells.Add(p.AttachedTargetType is null ? "" : Code(Short(p.AttachedTargetType)));
            cells.Add((p.Obsolete is null ? "" : $"**{L(language, "已弃用", "Obsolete")} {p.Obsolete.Replacement ?? p.Obsolete.Message}** ") +
                model.Text(p.LocalizedSummary, language, p.Summary ?? "", markFallback: true));
            cells.Add(Version(p.Since));
            return cells.ToArray();
        }));
    }

    private string Methods(IEnumerable<MethodKnowledge> methods, string language) =>
        Table([L(language, "签名", "Signature"), L(language, "说明", "Summary")], methods.Select(m => new[]
            { Code(m.Signature), model.Text(m.LocalizedSummary, language, m.Summary ?? "", markFallback: true) }));

    private string Enums(ComponentKnowledge entry, ComponentKnowledge[] items, string language)
    {
        var signatures = items.Prepend(entry).SelectMany(c => c.Properties.Select(p => p.Type)
            .Concat(c.Events.Select(e => e.ArgsType)).Concat(c.Methods.Select(m => m.Signature)));
        var names = signatures.SelectMany(signature => Regex.Matches(signature, @"[\w.]+").Select(m => m.Value)).ToHashSet(StringComparer.Ordinal);
        return Join(Bundle.Enums.Where(e => names.Contains(e.Name) || names.Contains($"{e.Namespace}.{e.Name}"))
            .Select(e => Sub(e.Name, Table([L(language, "成员", "Member"), L(language, "值", "Value"), L(language, "说明", "Summary")],
                e.Members.Select(m => new[] { Code(m.Name), m.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    model.Text(m.LocalizedSummary, language, m.Summary ?? "", markFallback: true) })))).ToArray());
    }

    private string Versions(ComponentKnowledge entry, string language, string path)
    {
        var added = Version(entry.Since);
        var changes = Bundle.Guides.Where(g => g.Kind == "migration" && g.References.Contains(entry.Id))
            .Select(g => $"- {Link(g.Id, Relative(path, GuidePath(g.Id, g.Content, language)))}");
        return Join(added.Length == 0 ? "" : $"{L(language, "新增于", "Since")} {added}",
            entry.Obsolete is null ? "" : $"**{L(language, "已弃用", "Obsolete")}** {entry.Obsolete.Message} " +
                (entry.Obsolete.Replacement is null ? "" : Reference(entry.Obsolete.Replacement, language, path)),
            string.Join('\n', changes));
    }

    private void AddExtensions(ComponentKnowledge entry, List<(PageSection, string)> sections, string language, string path)
    {
        foreach (var extension in entry.Extensions.OrderBy(e => e.Namespace, StringComparer.Ordinal))
        {
            var descriptor = Bundle.ExtensionDescriptors.Single(d => d.Namespace == extension.Namespace);
            Add(sections, "ext-" + extension.Namespace.Replace('.', '-'), model.Text(descriptor.Titles, language, extension.Namespace),
                Table([L(language, "字段", "Field"), L(language, "值", "Value")], extension.Fields.Select(f => new[]
                {
                    model.Text(descriptor.Fields.Single(d => d.Name == f.Name).Titles, language, f.Name),
                    string.Join(", ", f.Values.Select(v => f.Type is "id" or "id[]" ? Reference(v, language, path) : v))
                })));
        }
    }

    private string Examples(IEnumerable<string>? ids, string language) => FactsOnly ? "" :
        Join((ids ?? []).Select(id => Bundle.Examples.Single(e => e.Id == id)).Select(e =>
            Sub(model.Text(e.Titles, language, e.Id), Join(e.Files.Select(f => Fence(f.Content, f.Language)).ToArray()))).ToArray());

    private string Version(string? since) =>
        since is null || Bundle.Provenance.SinceBase is null && since == Bundle.Provenance.Version ? "" : Code(since);

    private string Reference(string id, string language, string path)
    {
        var bare = Bare(id);
        if (Bundle.ExternalTypes.SingleOrDefault(t => t.Id == bare) is { } external)
            return External(bare, external.Product, external.ProductVersion, external.Url);
        if (Bundle.Components.FirstOrDefault(c => c.Id == bare) is { } component)
        {
            var owner = component.Kind == "item" ? Bundle.Components.FirstOrDefault(c => c.Id == Owner(component)) : component;
            if (owner is { Kind: "control" or "service" })
            {
                var directory = owner.Kind == "control" ? "controls" : "services";
                var lang = owner.LocalizedSummary?.TryGet(language, out _) == true ? language : Bundle.Product.DefaultLanguage;
                return Link(component.Name, Relative(path, $"{directory}/{Slug(owner.Name)}/index-{lang}.md"));
            }
            if (component.Kind == "helper")
                return Link(component.Name, Relative(path, $"api-{language}.md") + "#helper-" + Slug(component.Name));
        }
        if (Bundle.Rules.Any(r => r.Id == bare))
        {
            var ruleLanguage = Bundle.Rules.Any(r => r.Statement.TryGet(language, out _)) ? language : Bundle.Product.DefaultLanguage;
            return Link(bare, Relative(path, $"guides/rules-{ruleLanguage}.md") + "#" + bare.ToLowerInvariant());
        }
        return Code(id.Contains('@') ? Short(bare) + " " + id[(id.LastIndexOf('@') + 1)..] : Short(bare));
    }

    private static string External(string id, string product, string version, string? target)
    {
        var title = $"{Short(id)} ({product} {version})";
        return Uri.TryCreate(target, UriKind.Absolute, out var url) && Portable(url)
            ? Link(title, url.AbsoluteUri) : Code(title);
    }

    private string GuidePath(string id, LocalizedText content, string language) =>
        $"guides/{id}-{(content.TryGet(language, out _) ? language : Bundle.Product.DefaultLanguage)}.md";

    private string Copy(LocalizedText? text, string language) => model.Text(text, language, markFallback: true);
    private static string Bare(string id) => id.Split('@', 2)[0];
    private static string Short(string id) => Regex.Replace(id.Length > 2 && id[1] == ':' ? id[2..] : id,
        @"(?:[\p{L}_][\p{L}0-9_]*\.)+(?=[\p{L}_])", "");
    private static string Sub(string title, string body) => string.IsNullOrWhiteSpace(body) ? "" : $"### {title}\n\n{body}";
    private static string Join(params string[] parts) => string.Join("\n\n", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    private static void Add(List<(PageSection, string)> sections, string id, string title, string body)
    {
        if (!string.IsNullOrWhiteSpace(body))
            sections.Add((new PageSection(id, title), body));
    }
}
