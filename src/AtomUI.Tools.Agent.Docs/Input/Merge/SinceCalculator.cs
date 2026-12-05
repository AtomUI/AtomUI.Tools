using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Docs.Input.Merge;

internal static class SinceCalculator
{
    private sealed record Fact((string Kind, string Owner, string Id) Key, string? Since, Action<string> Set);

    public static void Apply(BundleDocument bundle, BundleDocument? baseline, IReadOnlySet<string> resolvedTypes)
    {
        var current = bundle.Provenance.Version;
        bundle.Provenance.SinceBase = baseline?.Provenance.Version;
        var previous = new Dictionary<(string, string, string), string?>();
        if (baseline is not null)
        {
            var sharedTypes = baseline.ExternalTypes.Select(t => (Id: Bare(t.Id), t.Product))
                .Intersect(bundle.ExternalTypes.Where(t => resolvedTypes.Contains(Bare(t.Id))).Select(t => (Id: Bare(t.Id), t.Product)))
                .Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var fact in Facts(baseline))
            {
                previous.TryAdd(Normalize(fact.Key), fact.Since);
            }

            foreach (var fact in Facts(bundle))
            {
                var since = previous.TryGetValue(Normalize(fact.Key), out var inherited) ? inherited ?? baseline.Provenance.Version : current;
                fact.Set(fact.Since ?? since);
            }

            (string, string, string) Normalize((string Kind, string Owner, string Id) key) =>
                sharedTypes.Contains(Bare(key.Owner)) ? (key.Kind, Bare(key.Owner), Bare(key.Id)) : key;
            return;
        }

        foreach (var fact in Facts(bundle))
        {
            fact.Set(fact.Since ?? current);
        }
    }

    internal static string Bare(string value) => value.Split('@', 2)[0];

    private static IEnumerable<Fact> Facts(BundleDocument bundle)
    {
        foreach (var component in bundle.Components)
        {
            yield return new Fact(("type", component.Assembly ?? "", component.Id), component.Since, value => component.Since = value);
            foreach (var property in component.Properties)
                yield return Member(property.Id, property.DeclaredBy, property.Since, value => property.Since = value);
            foreach (var item in component.Events)
                yield return Member(item.Id, item.DeclaredBy, item.Since, value => item.Since = value);
            foreach (var item in component.Methods)
                yield return Member(item.Id, item.DeclaredBy, item.Since, value => item.Since = value);
            foreach (var part in component.SemanticParts)
                yield return new Fact(("part", component.Id, part.Name), part.Since, value => part.Since = value);
        }

        foreach (var type in bundle.DataTypes)
        {
            yield return new Fact(("type", type.Assembly ?? "", type.Id), type.Since, value => type.Since = value);
            foreach (var property in type.Properties)
                yield return Member(property.Id, property.DeclaredBy, property.Since, value => property.Since = value);
        }

        foreach (var item in bundle.Enums)
        {
            var owner = item.Id.Contains('@') ? item.Id : item.Assembly ?? "";
            yield return new Fact(("type", owner, item.Id), item.Since, value => item.Since = value);
            foreach (var value in item.Members)
                yield return Member(value.Id, item.Id, value.Since, since => value.Since = since);
        }

        foreach (var token in bundle.GlobalTokens)
            yield return new Fact(("global", token.Assembly ?? "", token.Name), token.Since, value => token.Since = value);
        foreach (var set in TokenSnapshotMerger.TokenSets(bundle))
        {
            foreach (var token in set.Tokens)
                yield return new Fact(("token", set.Id, token.Name), token.Since, value => token.Since = value);
        }
    }

    private static Fact Member(string id, string owner, string? since, Action<string> set) => new(("member", owner, id), since, set);
}
