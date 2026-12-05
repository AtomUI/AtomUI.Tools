using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Docs.Input;

internal static class AgentConfigReader
{
    private static readonly Regex RepositoryId = new(@"\A[^/\\\s]+/[^/\\\s]+\z", RegexOptions.CultureInvariant);
    private static readonly Regex ProductId = new(@"\A[A-Za-z0-9][A-Za-z0-9._-]*\z", RegexOptions.CultureInvariant);
    private static readonly Regex AliasId = new(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant);

    public static AgentConfig Read(string root)
    {
        var file = Path.Combine(root, "docs", "agent", "agent.config.json");
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            return Read(json.RootElement, root);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or InvalidDataException or ArgumentException or KeyNotFoundException)
        {
            throw new InvalidDataException($"{file}: {ex.Message}", ex);
        }
    }

    private static AgentConfig Read(JsonElement e, string root)
    {
        if (!e.TryGetProperty("standard", out var standard) || !standard.TryGetInt32(out var number) || number != 1)
        {
            throw new InvalidDataException("The supported Agent docs standard is 1.");
        }

        var repository = Required(e, "repository");
        Require(RepositoryId.IsMatch(repository), $"Invalid repository '{repository}'. Expected owner/name.");
        var projects = Paths(e, "projects", root, required: true);
        var ignored = Strings(e, "ignoredAssemblies").ToHashSet(StringComparer.OrdinalIgnoreCase);
        var products = e.GetProperty("products").EnumerateArray().Select(ReadProduct).ToArray();
        Require(products.Length > 0, "At least one product is required.");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var assemblies = new HashSet<string>(ignored, StringComparer.OrdinalIgnoreCase);
        var roots = new List<string>();
        var sampleRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var product in products)
        {
            Require(ProductId.IsMatch(product.Id) && ids.Add(product.Id), $"Invalid or duplicate product id '{product.Id}'.");
            foreach (var alias in product.Aliases)
            {
                Require(AliasId.IsMatch(alias) && ids.Add(alias), $"Invalid or duplicate alias '{alias}' for '{product.Id}'.");
            }

            foreach (var assembly in product.Assemblies)
            {
                Require(assemblies.Add(assembly), $"Assembly '{assembly}' is assigned more than once or is ignored.");
            }

            var narrative = ConfigPath(root, product.NarrativeRoot);
            Require(!roots.Any(other => IsInside(other, narrative) || IsInside(narrative, other)),
                $"Narrative root '{product.NarrativeRoot}' overlaps another product narrative root.");
            roots.Add(narrative);
            if (product.Samples is { } samples)
            {
                Require(sampleRoots.Add(ConfigPath(root, samples)), $"Duplicate sample root '{samples}'.");
            }

            foreach (var theme in product.ThemeFiles ?? [])
            {
                ConfigPath(root, theme);
            }
        }

        var rules = new Dictionary<string, DiagnosticSeverity>(StringComparer.Ordinal);
        if (e.TryGetProperty("ruleSeverity", out var severity))
        {
            foreach (var rule in severity.EnumerateObject())
            {
                rules.Add(rule.Name, rule.Value.GetString() switch
                {
                    "warning" => DiagnosticSeverity.Warning,
                    "error" => DiagnosticSeverity.Error,
                    _ => throw new InvalidDataException($"Invalid severity for '{rule.Name}'. Expected warning or error."),
                });
            }
        }

        return new AgentConfig(number, repository, projects, Optional(e, "targetFramework"), ignored, rules,
            Paths(e, "extractionPlugins", root, required: false), products);

        ProductConfig ReadProduct(JsonElement product)
        {
            var id = Required(product, "id");
            var level = Required(product, "level");
            var visibility = Required(product, "visibility");
            Require(level is "L1" or "L2" or "L3", $"Invalid compliance level '{level}' for '{id}'.");
            Require(visibility is "public" or "internal", $"Invalid visibility '{visibility}' for '{id}'.");
            var languages = Strings(product, "languages", required: true);
            var defaultLanguage = Required(product, "defaultLanguage");
            Require(languages.All(l => l is "cn" or "en") && languages.Distinct().Count() == languages.Length && languages.Contains(defaultLanguage),
                $"Invalid languages or default language for '{id}'.");
            var description = product.GetProperty("description");
            Require(languages.All(language => Optional(description, language) is not null), $"Missing localized description for '{id}'.");
            var narrative = Optional(product, "narrativeRoot") ?? (e.GetProperty("products").GetArrayLength() == 1
                ? "docs/agent" : throw new InvalidDataException($"Product '{id}' requires narrativeRoot."));
            var samples = Optional(product, "samples") ?? (e.GetProperty("products").GetArrayLength() == 1 ? "samples/Agent" : null);
            Require(level != "L3" || samples is not null, $"Product '{id}' requires samples at L3.");
            return new ProductConfig(id, Strings(product, "aliases"), Required(product, "displayName"), description.Clone(),
                level, visibility, languages, defaultLanguage, Strings(product, "assemblies", required: true),
                Optional(product, "carrierPackage"), narrative, samples,
                product.TryGetProperty("themeFiles", out _) ? Strings(product, "themeFiles") : null,
                Copy(product, "groups"), Copy(product, "relatedDocs"));
        }
    }

    private static string[] Paths(JsonElement e, string name, string root, bool required)
        => Strings(e, name, required).Select(path => ConfigPath(root, path)).ToArray();

    private static string ConfigPath(string root, string path)
    {
        Require(!Path.IsPathRooted(path), $"Expected a repository-relative path: '{path}'.");
        var full = Path.GetFullPath(path, root);
        Require(IsInside(root, full), $"Path '{path}' leaves the repository.");
        return full;
    }

    private static bool IsInside(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static string[] Strings(JsonElement e, string name, bool required = false)
    {
        var values = e.TryGetProperty(name, out var value)
            ? value.EnumerateArray().Select(x => x.GetString()?.Trim() ?? "").ToArray()
            : [];
        Require((!required || values.Length > 0) && values.All(x => x.Length > 0), $"Invalid or missing '{name}'.");
        return values;
    }

    private static string Required(JsonElement e, string name)
        => Optional(e, name) ?? throw new InvalidDataException($"Missing '{name}'.");

    private static string? Optional(JsonElement e, string name)
        => e.TryGetProperty(name, out var value) && value.GetString()?.Trim() is { Length: > 0 } result ? result : null;

    private static JsonElement Copy(JsonElement e, string name) => e.TryGetProperty(name, out var value) ? value.Clone() : default;

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidDataException(message);
        }
    }
}
