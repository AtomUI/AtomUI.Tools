using System.Text.RegularExpressions;

namespace AtomUI.Tools.Agent.Knowledge;

/// <summary>Validates Token snapshot version and references to variants.</summary>
public static class TokenValuesValidator
{
    private const string VariantIdPattern = @"\A[a-z0-9]+(-[a-z0-9]+)*\z";

    public static IReadOnlyList<string> Validate(TokenValuesDocument document)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        var diagnostics = new List<string>();
        if (document.ContractVersion != 1)
        {
            diagnostics.Add($"token-values: unsupported contractVersion '{document.ContractVersion}'.");
        }

        if (document.Variants.Count == 0)
        {
            diagnostics.Add("token-values: variants is empty.");
        }

        var variants = new HashSet<string>(StringComparer.Ordinal);
        foreach (var variant in document.Variants)
        {
            if (!variants.Add(variant.Id))
            {
                diagnostics.Add($"token-values: duplicate variant id '{variant.Id}'.");
            }

            if (!Regex.IsMatch(variant.Id, VariantIdPattern, RegexOptions.CultureInvariant))
            {
                diagnostics.Add($"token-values: variant id '{variant.Id}' is not kebab-case.");
            }
        }

        CheckDuplicates(document.GlobalTokens.Select(t => t.Token), "global Token", diagnostics);
        CheckDuplicates(document.ControlTokens.Select(s => s.TokenSet), "control Token set", diagnostics);
        foreach (var token in document.GlobalTokens)
        {
            ValidateValues(token.Token, token.Values, variants, diagnostics);
        }

        foreach (var set in document.ControlTokens)
        {
            CheckDuplicates(set.Tokens.Select(t => t.Token), $"Token in '{set.TokenSet}'", diagnostics);
            foreach (var token in set.Tokens)
            {
                ValidateValues($"{set.TokenSet}/{token.Token}", token.Values, variants, diagnostics);
            }
        }

        return diagnostics;
    }

    private static void CheckDuplicates(IEnumerable<string> keys, string kind, List<string> diagnostics)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            if (!seen.Add(key))
            {
                diagnostics.Add($"token-values: duplicate {kind} '{key}'.");
            }
        }
    }

    private static void ValidateValues(
        string token, List<TokenVariantValueKnowledge> values, HashSet<string> variants, List<string> diagnostics)
    {
        CheckDuplicates(values.Select(v => v.Variant), $"variant of '{token}'", diagnostics);
        foreach (var value in values)
        {
            if (!variants.Contains(value.Variant))
            {
                diagnostics.Add($"token-values: value of '{token}' references undeclared variant '{value.Variant}'.");
            }
        }
    }
}
