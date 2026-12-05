using System.Text.RegularExpressions;
using AtomUI.Tools.Agent.Knowledge;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using YamlDotNet.RepresentationModel;

namespace AtomUI.Tools.Agent.Docs.Input.Merge;

internal static class NarrativeMerge
{
    private static readonly string[][] SectionTitles =
    [
        ["何时使用", "When to use"], ["何时不用", "When not to use"], ["组合方式", "Composition"], ["注意事项", "Pitfalls"]
    ];

    public static void Apply(BundleDocument bundle, ProductConfig config, IReadOnlyList<DependencyBundle> dependencies,
        string repository, string root, BundleDocument? baseline)
    {
        var languages = bundle.Product.Languages;
        var complete = config.Level == "L3";
        var entries = bundle.Components.ToDictionary(c => c.Id, StringComparer.Ordinal);
        var references = new NarrativeReferences(bundle, dependencies);
        var used = new HashSet<string>(StringComparer.Ordinal);
        var componentRoot = Path.Combine(root, "components");
        foreach (var primary in Primaries(componentRoot, SearchOption.AllDirectories, languages))
        {
            var owner = new ComponentKnowledge();
            var narrative = new ComponentNarrativeKnowledge { Source = Relative(repository, primary) };
            var summaryText = new LocalizedText();
            List<string>? primaryIds = null;
            foreach (var (language, path) in Translations(primary))
            {
                var (yaml, markdown, offset) = ReadFrontmatter(path);
                var ids = Sequence(yaml, "components").ToList();
                var summary = Scalar(yaml, "summary");
                if (ids.Count == 0 || string.IsNullOrWhiteSpace(summary) || summary.Length > (language == "cn" ? 80 : 160) ||
                    summary.Contains('\n') || Regex.IsMatch(summary, @"\]\(|https?://|<a\s", RegexOptions.IgnoreCase))
                    throw new InvalidDataException($"'{path}': components and a short, single-line summary are required.");

                var examples = Sequence(yaml, "examples").ToList();
                var alternatives = AlternativeEntries(yaml).ToArray();
                if (primaryIds is null)
                {
                    primaryIds = ids;
                    foreach (var id in ids)
                    {
                        if (!entries.TryGetValue(id, out var entry) || !used.Add(id) ||
                            (id != ids[0] && entry.Kind != "item"))
                            throw new InvalidDataException($"'{path}': unknown, repeated or ineligible component '{id}'.");
                        if (id == ids[0])
                            owner = entry;
                        else
                            entry.NarrativeOf = owner.Id;
                        entry.LocalizedSummary = summaryText;
                    }
                    narrative.Examples = examples;
                    narrative.Alternatives = alternatives.Select(a => new AlternativeKnowledge { Component = a.Id, When = new LocalizedText() }).ToList();
                    owner.Narrative = narrative;
                }
                else if (!primaryIds.SequenceEqual(ids) || !narrative.Examples.SequenceEqual(examples) ||
                         !narrative.Alternatives.Select(a => a.Component).SequenceEqual(alternatives.Select(a => a.Id)))
                {
                    throw new InvalidDataException($"'{path}': components, examples or alternatives differ from '{primary}'.");
                }

                for (var i = 0; i < alternatives.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(alternatives[i].When))
                        throw new InvalidDataException($"'{path}': missing condition for alternative '{alternatives[i].Id}'.");
                    narrative.Alternatives[i].When.Set(language, alternatives[i].When);
                }

                summaryText.Set(language, summary);
                var sections = Sections(markdown, path);
                var languageIndex = language == "cn" ? 0 : 1;
                for (var i = 0; i < SectionTitles.Length; i++)
                {
                    var title = SectionTitles[i][languageIndex];
                    if (!sections.TryGetValue(title, out var body) || string.IsNullOrWhiteSpace(body))
                    {
                        if (i != 2)
                            throw new InvalidDataException($"'{path}': missing section '{title}'.");
                        continue;
                    }

                    var target = i switch
                    {
                        0 => narrative.Usage ??= new(), 1 => narrative.NotUsage ??= new(),
                        2 => narrative.Composition ??= new(), _ => narrative.Pitfalls ??= new()
                    };
                    target.Set(language, body);
                }

                var pitfalls = narrative.Pitfalls!;
                if (pitfalls.TryGet(language, out var bullets) && !ValidPitfalls(bullets, language))
                    throw new InvalidDataException($"'{path}': pitfalls must use a list with severity labels.");
                var declared = references.Read(markdown, path, offset, owner, narrative.Rules);
                AddDistinct(narrative.References, declared);
            }

            if (complete && narrative.Examples.Count == 0)
                throw new InvalidDataException($"'{primary}': L3 requires at least one example.");
        }

        foreach (var component in bundle.Components)
        {
            if ((complete || component.Kind is "control" or "service" or "helper") && !used.Contains(component.Id))
                throw new InvalidDataException($"'{component.Id}' has no narrative under '{componentRoot}'.");
        }

        var productRoot = Path.Combine(root, "product");
        ReadGuide("setup");
        ReadGuide("theming");
        foreach (var path in Primaries(Path.Combine(productRoot, "migration"), SearchOption.TopDirectoryOnly, languages))
            ReadGuide("migration", Path.GetFileNameWithoutExtension(path));

        if (!bundle.Guides.Any(g => g.Id == "setup") ||
            bundle.Provenance.ThemeContract is not null && !bundle.Guides.Any(g => g.Id == "theming"))
            throw new InvalidDataException($"'{productRoot}': missing setup or required theming guide.");
        if (complete && baseline is not null && HasBreakingChange(baseline, bundle) &&
            !bundle.Guides.Any(g => g.Version == bundle.Provenance.Version))
            throw new InvalidDataException($"'{productRoot}': missing migration guide for '{bundle.Provenance.Version}'.");

        var primaryRules = Path.Combine(productRoot, "rules.md");
        var rules = new Dictionary<string, BundleRule>(StringComparer.Ordinal);
        foreach (var (language, path) in Translations(primaryRules))
        {
            var current = Sections(Read(path), path);
            if (language != config.DefaultLanguage && !rules.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(current.Keys))
                throw new InvalidDataException($"'{path}': rule IDs differ from '{primaryRules}'.");

            foreach (var (id, body) in current)
            {
                if (!Regex.IsMatch(id, @"^R-[A-Z0-9]+(?:-[A-Z0-9]+)*$"))
                    throw new InvalidDataException($"'{path}': invalid rule ID '{id}'.");
                var list = RuleFields(body, path, id);
                if (language == config.DefaultLanguage)
                    rules.Add(id, new BundleRule { Id = id, Level = list.Level, BadExample = list.Bad, GoodExample = list.Good });
                var rule = rules[id];
                if (rule.Level != list.Level || rule.BadExample != list.Bad || rule.GoodExample != list.Good)
                    throw new InvalidDataException($"'{path}': level or examples differ for rule '{id}'.");
                rule.Statement.Set(language, list.Statement);
                AddDistinct(rule.References, references.Read(list.Statement, path, 0));
            }
        }

        if (rules.Count == 0)
            throw new InvalidDataException($"'{primaryRules}': at least one rule is required.");
        bundle.Rules = rules.Values.ToList();

        var exampleIds = bundle.Components.SelectMany(c => c.Narrative?.Examples ?? [])
            .Concat(bundle.Guides.SelectMany(g => g.Examples)).ToHashSet(StringComparer.Ordinal);
        bundle.Examples = ExampleReader.Read(config, repository, languages, exampleIds, complete);
        if (complete)
        {
            var setup = bundle.Guides.Single(g => g.Id == "setup");
            if (!setup.Examples.Contains("setup-program", StringComparer.Ordinal))
                throw new InvalidDataException($"'{setup.Source}': L3 setup requires the 'setup-program' example.");
            foreach (var example in bundle.Examples)
                references.ValidateExample(example, config.Samples!);
        }
        return;

        IEnumerable<(string Language, string Path)> Translations(string primary)
        {
            foreach (var language in languages)
            {
                var path = language == config.DefaultLanguage ? primary : primary[..^3] + "." + language + ".md";
                if (File.Exists(path))
                    yield return (language, path);
                else if (complete)
                    throw new InvalidDataException($"Missing L3 narrative '{path}'.");
            }
        }

        void ReadGuide(string kind, string? version = null)
        {
            var primary = version is null ? Path.Combine(productRoot, kind + ".md") :
                Path.Combine(productRoot, kind, version + ".md");
            if (!File.Exists(primary))
                return;
            if (version is not null)
                Knowledge.Versioning.ProductVersion.Parse(version);
            var guide = new BundleGuide
            {
                Id = version is null ? kind : $"{kind}-{version}", Kind = kind, Version = version, Source = Relative(repository, primary)
            };
            var first = true;
            foreach (var (language, path) in Translations(primary))
            {
                var markdown = Read(path).Trim();
                var ast = Markdown.Parse(markdown);
                if (ast.FirstOrDefault() is HeadingBlock { Level: 1 } heading)
                    markdown = markdown[(heading.Span.End + 1)..].Trim();
                if (string.IsNullOrWhiteSpace(markdown))
                    throw new InvalidDataException($"'{path}': guide is empty.");
                guide.Content.Set(language, markdown);
                var examples = new List<string>();
                AddDistinct(guide.References, references.Read(markdown, path, 0, examples: examples));
                if (first)
                    guide.Examples = examples;
                else if (!guide.Examples.SequenceEqual(examples))
                    throw new InvalidDataException($"'{path}': referenced examples differ from '{primary}'.");
                first = false;
            }
            bundle.Guides.Add(guide);
        }
    }

    private static IEnumerable<string> Primaries(string directory, SearchOption search, IEnumerable<string> languages)
        => Directory.Exists(directory) ? Directory.EnumerateFiles(directory, "*.md", search)
            .Where(p => !languages.Any(l => p.EndsWith("." + l + ".md", StringComparison.Ordinal))).Order(StringComparer.Ordinal) : [];

    private static (YamlMappingNode Yaml, string Markdown, int Offset) ReadFrontmatter(string path)
    {
        var content = Read(path);
        var end = content.StartsWith("---\n", StringComparison.Ordinal) ? content.IndexOf("\n---\n", 4, StringComparison.Ordinal) : -1;
        if (end < 0)
            throw new InvalidDataException($"'{path}':1: missing YAML frontmatter.");

        var stream = new YamlStream();
        try
        {
            stream.Load(new StringReader(content[4..end]));
        }
        catch (YamlDotNet.Core.YamlException ex)
        {
            throw new InvalidDataException($"'{path}':{ex.Start.Line + 1}:{ex.Start.Column}: {ex.Message}", ex);
        }

        if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is not YamlMappingNode map)
            throw new InvalidDataException($"'{path}':1: YAML frontmatter must be a mapping.");
        return (map, content[(end + 5)..], content[..(end + 5)].Count(c => c == '\n'));
    }

    private static bool ValidPitfalls(string body, string language)
    {
        if (Markdown.Parse(body) is not [ListBlock list])
            return false;
        var labels = language == "cn" ? new[] { "必须", "禁止", "注意" } : ["Must", "Must not", "Note"];
        return list.All(item => item is ListItemBlock { Count: > 0 } entry &&
            entry[0] is ParagraphBlock paragraph && paragraph.Inline?.FirstChild is EmphasisInline emphasis &&
            emphasis.DelimiterCount == 2 && labels.Contains(emphasis.FirstChild?.ToString()?.TrimEnd(':', '：'), StringComparer.OrdinalIgnoreCase));
    }

    private static Dictionary<string, string> Sections(string markdown, string path)
    {
        var headers = Markdown.Parse(markdown).OfType<HeadingBlock>().Where(h => h.Level == 2).ToArray();
        var sections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < headers.Length; i++)
        {
            var header = headers[i];
            var title = string.Concat(header.Inline?.Select(inline => inline.ToString()) ?? []).Trim();
            var end = i + 1 < headers.Length ? headers[i + 1].Span.Start : markdown.Length;
            if (!sections.TryAdd(title, markdown[(header.Span.End + 1)..end].Trim()))
                throw new InvalidDataException($"'{path}':{header.Line + 1}: repeated section '{title}'.");
        }
        return sections;
    }

    private static (string Level, string Statement, string Bad, string Good) RuleFields(string body, string path, string id)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["等级"] = "level", ["规则"] = "rule", ["反例"] = "bad example", ["正例"] = "good example"
        };
        foreach (var line in body.Split('\n'))
        {
            var match = Regex.Match(line, @"^\s*-\s*([^:：]+)[:：]\s*(.+)$");
            if (match.Success)
            {
                var key = match.Groups[1].Value.Trim();
                if (!fields.TryAdd(aliases.GetValueOrDefault(key, key), match.Groups[2].Value.Trim()))
                    throw new InvalidDataException($"'{path}': repeated field '{key}' in rule '{id}'.");
            }
        }
        var level = fields.GetValueOrDefault("level")?.ToLowerInvariant() switch
        {
            "必须" or "must" => "must", "禁止" or "must not" or "must-not" => "must-not", _ => null
        };
        if (level is null || !fields.TryGetValue("rule", out var statement) ||
            !fields.TryGetValue("bad example", out var bad) || !fields.TryGetValue("good example", out var good) || bad == good)
            throw new InvalidDataException($"'{path}': rule '{id}' requires a level, statement and distinct bad and good examples.");
        return (level, statement, UnwrapCode(bad), UnwrapCode(good));
    }

    private static string UnwrapCode(string value) => Markdown.Parse(value).Descendants<CodeInline>().SingleOrDefault()?.Content ?? value;
    private static IEnumerable<string> Sequence(YamlMappingNode map, string key)
    {
        if (!map.Children.TryGetValue(new YamlScalarNode(key), out var node))
            return [];
        if (node is not YamlSequenceNode list || list.Any(x => x is not YamlScalarNode { Value.Length: > 0 }))
            throw new InvalidDataException($"Expected a sequence of strings for '{key}'.");
        return list.Select(x => ((YamlScalarNode)x).Value!);
    }

    private static string Scalar(YamlMappingNode map, string key) =>
        map.Children.TryGetValue(new YamlScalarNode(key), out var node) && node is YamlScalarNode value ? value.Value ?? "" : "";

    private static IEnumerable<(string Id, string When)> AlternativeEntries(YamlMappingNode map) =>
        !map.Children.TryGetValue(new YamlScalarNode("alternatives"), out var node) ? [] :
        node is YamlSequenceNode list ? list.Select(item => item is YamlMappingNode alternative
            ? (Scalar(alternative, "component"), Scalar(alternative, "when")) : throw new InvalidDataException("Expected an alternative mapping.")) :
        throw new InvalidDataException("Expected a sequence of alternatives.");

    internal static string Read(string path) => File.ReadAllText(path).ReplaceLineEndings("\n");
    internal static string Relative(string root, string path) => Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');

    internal static void AddDistinct(List<string> target, IEnumerable<string> values)
    {
        foreach (var value in values)
            if (!target.Contains(value, StringComparer.Ordinal))
                target.Add(value);
    }

    private static bool HasBreakingChange(BundleDocument baseline, BundleDocument bundle) =>
        Facts(baseline).Except(Facts(bundle), StringComparer.Ordinal).Any();

    private static IEnumerable<string> Facts(BundleDocument bundle) =>
        bundle.Components.Select(c => c.Id).Concat(bundle.DataTypes.Select(d => d.Id))
            .Concat(bundle.Components.SelectMany(c => c.Properties).Concat(bundle.DataTypes.SelectMany(c => c.Properties))
                .Where(p => !p.DeclaredBy.Contains('@')).Select(p => $"{p.Id}|{p.Type}|{p.Access}"))
            .Concat(bundle.Components.SelectMany(c => c.Events).Where(e => !e.DeclaredBy.Contains('@')).Select(e => $"{e.Id}|{e.ArgsType}|{e.Kind}"))
            .Concat(bundle.Components.SelectMany(c => c.Methods).Where(m => !m.DeclaredBy.Contains('@')).Select(m => $"{m.Id}|{m.Signature}"))
            .Concat(bundle.Enums.Where(e => !e.Id.Contains('@')).SelectMany(e => e.Members.Select(m => $"{m.Id}|{m.Value}").Prepend(e.Id)));
}
