using AtomUI.Tools.Agent.Docs.Tokens;
using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Docs.Input.Merge;

internal sealed record DependencyBundle(BundleDependency Dependency, BundleDocument Document)
{
    public bool Owns(string? assembly) => Document.Assemblies.Any(a => a.Name == assembly &&
        string.Equals(a.PackageId, Dependency.PackageId, StringComparison.OrdinalIgnoreCase));
}

internal static class TokenSnapshotMerger
{
    public static IEnumerable<ControlTokensKnowledge> TokenSets(BundleDocument bundle) =>
        bundle.Components.Select(c => c.ControlTokens).OfType<ControlTokensKnowledge>().Concat(bundle.StandaloneControlTokens);

    public static void Apply(BundleDocument bundle, IReadOnlyList<DependencyBundle> dependencies, MergeOptions options,
        bool singleProduct, bool unresolvedDependencies, TextWriter diagnostics)
    {
        var tokens = new Dictionary<string, ControlTokensKnowledge>(StringComparer.Ordinal);
        foreach (var set in TokenSets(bundle))
        {
            if (!tokens.TryAdd(set.Id, set))
                throw new InvalidDataException($"Repeated control Token set id '{set.Id}' in '{bundle.Product.Id}'.");
        }
        var path = TokenEvidence.SnapshotPath(options.WorkDirectory, bundle.Product.Id);
        var legacy = Path.Combine(options.WorkDirectory, "token-values.json");
        if (options.VerifiedTokens is null && !File.Exists(path) && singleProduct && File.Exists(legacy))
        {
            path = legacy;
        }

        var content = options.VerifiedTokens is { } verified ? verified.Content : File.Exists(path) ? File.ReadAllText(path) : null;
        if (content is null)
        {
            if (tokens.Count > 0 || bundle.GlobalTokens.Count > 0)
                throw new InvalidDataException($"Required token snapshot '{path}' is missing.");
            return;
        }

        try
        {
            var snapshot = TokenValuesJson.Read(content);
            var errors = TokenValuesValidator.Validate(snapshot);
            if (errors.Count > 0)
                throw new InvalidDataException(string.Join(Environment.NewLine, errors));

            bundle.Provenance.ThemeContract = snapshot.ContractVersion;
            bundle.TokenVariants = snapshot.Variants;
            var globals = bundle.GlobalTokens.ToDictionary(t => t.Name, StringComparer.Ordinal);
            foreach (var token in snapshot.GlobalTokens)
            {
                if (!globals.TryGetValue(token.Token, out var target))
                    throw new InvalidDataException($"No global Token named '{token.Token}' in '{bundle.Product.Id}'.");
                target.Values = token.Values;
            }

            foreach (var group in snapshot.ControlTokens)
            {
                if (tokens.TryGetValue(group.TokenSet, out var own))
                {
                    ApplyValues(group, own);
                    continue;
                }

                var candidates = dependencies.SelectMany(d => d.Document.StandaloneControlTokens.Select(t => (Token: t, t.Assembly))
                        .Concat(d.Document.Components.Where(c => c.ControlTokens is not null).Select(c => (Token: c.ControlTokens!, c.Assembly)))
                        .Where(t => t.Token.Id == group.TokenSet && d.Owns(t.Assembly))
                        .Select(t => (Dependency: d.Document.Provenance, t.Token)))
                    .DistinctBy(c => (c.Dependency.Product, c.Dependency.Version, c.Token.Id)).ToArray();
                if (candidates.Length == 0 && unresolvedDependencies)
                {
                    diagnostics.WriteLine($"warning: '{path}': skipped external Token set '{group.TokenSet}' with no resolved owner.");
                    continue;
                }

                if (candidates.Length != 1)
                    throw new InvalidDataException($"Unable to uniquely assign Token set '{group.TokenSet}' to a dependency.");

                var (provenance, declaration) = candidates[0];
                VerifyTokenNames(group, declaration);
                bundle.ExternalTokenValues.Add(new ExternalTokenValuesKnowledge
                {
                    TokenSet = group.TokenSet, Product = provenance.Product,
                    ProductVersion = provenance.Version, Values = group.Tokens
                });
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or FormatException or System.Text.Json.JsonException)
        {
            throw new InvalidDataException($"Invalid Token snapshot '{path}': {ex.Message}", ex);
        }
    }

    private static void ApplyValues(ControlTokenValuesKnowledge group, ControlTokensKnowledge declaration)
    {
        var byName = VerifyTokenNames(group, declaration);
        foreach (var value in group.Tokens)
            byName[value.Token].Values = value.Values;
    }

    private static Dictionary<string, TokenKnowledge> VerifyTokenNames(ControlTokenValuesKnowledge group, ControlTokensKnowledge declaration)
    {
        var byName = declaration.Tokens.ToDictionary(t => t.Name, StringComparer.Ordinal);
        foreach (var token in group.Tokens)
        {
            if (!byName.ContainsKey(token.Token))
                throw new InvalidDataException($"Token set '{group.TokenSet}' has no declaration for '{token.Token}'.");
        }

        return byName;
    }
}
