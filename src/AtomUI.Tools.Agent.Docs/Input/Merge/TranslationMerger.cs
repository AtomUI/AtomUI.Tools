using AtomUI.Tools.Agent.Docs.I18n;
using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Docs.Input.Merge;

internal static class TranslationMerger
{
    public static void Apply(BundleDocument bundle, ProductInput input, string root, TextWriter diagnostics)
    {
        var eligible = input.Manifests.SelectMany(XliffCheck.CollectSummaries)
            .ToLookup(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        var translations = new Dictionary<string, XliffDocument>(StringComparer.Ordinal);
        foreach (var language in bundle.Product.Languages.Where(l => l != "en"))
        {
            var culture = language == "cn" ? "zh-CN" : language;
            var path = Path.Combine(root, "i18n", culture + ".xlf");
            var document = XliffDocument.Load(path);
            if (File.Exists(path) && !document.Culture.Equals(culture, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"'{path}' targets '{document.Culture}', expected '{culture}'.");

            foreach (var id in eligible.Select(g => g.Key))
            {
                var hasTarget = document.Units.TryGetValue(id, out var unit) && !string.IsNullOrWhiteSpace(unit.Target);
                if (hasTarget && !eligible[id].All(source => source == unit!.Source))
                {
                    var message = $"'{path}': stale translation for '{id}'.";
                    if (input.Config.Level != "L1")
                        throw new InvalidDataException(message);
                    diagnostics.WriteLine($"warning: {message}");
                }
                if (!hasTarget && input.Config.Level == "L3")
                    throw new InvalidDataException($"'{path}': missing translation for '{id}'.");
            }

            translations.Add(language, document);
        }

        foreach (var c in bundle.Components)
        {
            c.LocalizedSummary = Text(c.Id, c.Summary);
            foreach (var p in c.Properties) p.LocalizedSummary = Text(p.Id, p.Summary, !p.DeclaredBy.Contains('@'));
            foreach (var e in c.Events) e.LocalizedSummary = Text(e.Id, e.Summary, !e.DeclaredBy.Contains('@'));
            foreach (var m in c.Methods) m.LocalizedSummary = Text(m.Id, m.Summary, !m.DeclaredBy.Contains('@'));
            foreach (var p in c.PseudoClasses) p.LocalizedSummary = Text(null, p.Summary);
        }
        foreach (var t in bundle.DataTypes)
        {
            t.LocalizedSummary = Text(t.Id, t.Summary);
            foreach (var p in t.Properties) p.LocalizedSummary = Text(p.Id, p.Summary, !p.DeclaredBy.Contains('@'));
        }
        foreach (var t in bundle.Enums)
        {
            t.LocalizedSummary = Text(t.Id, t.Summary, !t.Id.Contains('@'));
            foreach (var m in t.Members) m.LocalizedSummary = Text(m.Id, m.Summary, !t.Id.Contains('@'));
        }
        foreach (var t in bundle.GlobalTokens) t.LocalizedSummary = Text(null, t.Summary);
        foreach (var set in TokenSnapshotMerger.TokenSets(bundle))
        foreach (var token in set.Tokens)
            token.LocalizedSummary = Text(null, token.Summary);

        LocalizedText? Text(string? id, string? source, bool own = true)
        {
            if (string.IsNullOrWhiteSpace(source))
                return null;

            var text = new LocalizedText();
            foreach (var language in bundle.Product.Languages)
            {
                if (language == "en")
                    text.Set(language, source);
                else if (own && id is not null && translations[language].Units.TryGetValue(id, out var unit) &&
                         unit.Source == source && !string.IsNullOrWhiteSpace(unit.Target))
                    text.Set(language, unit.Target);
            }
            text.Set("en", source);
            return text;
        }
    }
}
