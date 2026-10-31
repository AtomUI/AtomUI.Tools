using System.Text.Json;
using System.Text.RegularExpressions;
using AtomUI.Tools.LLMsGenerator.Localization;

namespace AtomUI.Tools.LLMsGenerator.Config;

public static partial class LLMsGeneratorConfigReader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    public const int SupportedSchemaVersion = 1;

    public static IReadOnlyList<LLMsForbiddenPattern> CompileForbiddenPatterns(
        LLMsGeneratorConfig config,
        string configPath)
    {
        var patterns = new List<LLMsForbiddenPattern>();
        foreach (var entry in config.ForbiddenPatterns)
        {
            if (entry.Length != 2 || string.IsNullOrWhiteSpace(entry[0]) || string.IsNullOrWhiteSpace(entry[1]))
            {
                throw new InvalidOperationException(
                    $"LLMS config '{configPath}' forbiddenPatterns entries must be non-empty [label, pattern] pairs.");
            }

            try
            {
                patterns.Add(new LLMsForbiddenPattern(
                    entry[0],
                    new Regex(entry[1], RegexOptions.IgnoreCase | RegexOptions.Compiled)));
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException(
                    $"LLMS config '{configPath}' forbiddenPatterns pattern for '{entry[0]}' is invalid: {exception.Message}");
            }
        }

        return patterns;
    }

    public static LLMsGeneratorConfig Read(string configPath)
    {
        if (string.IsNullOrWhiteSpace(configPath))
        {
            throw new ArgumentException("LLMS config path is required.", nameof(configPath));
        }

        if (!File.Exists(configPath))
        {
            throw new FileNotFoundException("LLMS config file was not found.", configPath);
        }

        var json = File.ReadAllText(configPath);
        LLMsGeneratorConfig? config;
        try
        {
            config = JsonSerializer.Deserialize<LLMsGeneratorConfig>(json, JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(
                $"LLMS config '{configPath}' is invalid: {exception.Message}", exception);
        }

        if (config is null)
        {
            throw new InvalidOperationException($"Unable to read LLMS config file: {configPath}");
        }

        Validate(config, configPath);
        return config;
    }

    private static void Validate(LLMsGeneratorConfig config, string configPath)
    {
        if (config.SchemaVersion != SupportedSchemaVersion)
        {
            throw new InvalidOperationException(
                $"Unsupported LLMS config schemaVersion '{config.SchemaVersion}' in {configPath}.");
        }

        _ = CompileForbiddenPatterns(config, configPath);

        Require(config.ProjectId, nameof(config.ProjectId), configPath);
        if (config.ProjectId is "." or ".." || !ProjectIdRegex().IsMatch(config.ProjectId))
        {
            throw new InvalidOperationException(
                $"LLMS config '{configPath}' projectId '{config.ProjectId}' must contain only letters, digits, '.', '_' or '-'.");
        }

        Require(config.DisplayName, nameof(config.DisplayName), configPath);
        Require(config.DefaultLanguage, nameof(config.DefaultLanguage), configPath);

        if (config.Languages.Count == 0)
        {
            throw new InvalidOperationException($"LLMS config '{configPath}' must define at least one language.");
        }

        if (!config.Languages.Contains(config.DefaultLanguage, StringComparer.Ordinal))
        {
            throw new InvalidOperationException(
                $"LLMS config '{configPath}' defaultLanguage must be present in languages.");
        }

        foreach (var language in config.Languages)
        {
            if (!LLMsLanguages.IsSupported(language))
            {
                throw new InvalidOperationException(
                    $"LLMS config '{configPath}' has unsupported language '{language}'.");
            }
        }

        if (config.Languages.Count != 1)
        {
            throw new InvalidOperationException(
                $"LLMS config '{configPath}' languages must contain only defaultLanguage until multi-language generation is supported.");
        }

        foreach (var language in config.Languages)
        {
            if (!config.Description.TryGetValue(language, out var description) || string.IsNullOrWhiteSpace(description))
            {
                throw new InvalidOperationException(
                    $"LLMS config '{configPath}' lacks description for language '{language}'.");
            }
        }

        if (config.ControlSets.Count == 0)
        {
            throw new InvalidOperationException($"LLMS config '{configPath}' must define at least one control set.");
        }

        foreach (var controlSet in config.ControlSets)
        {
            Require(controlSet.Id, $"{nameof(config.ControlSets)}[].{nameof(controlSet.Id)}", configPath);
            Require(controlSet.Platform, $"{nameof(config.ControlSets)}[].{nameof(controlSet.Platform)}", configPath);
            Require(controlSet.DocsRoot, $"{nameof(config.ControlSets)}[].{nameof(controlSet.DocsRoot)}", configPath);

            foreach (var category in controlSet.Categories)
            {
                foreach (var language in config.Languages)
                {
                    if (!category.Titles.TryGetValue(language, out var title) || string.IsNullOrWhiteSpace(title))
                    {
                        throw new InvalidOperationException(
                            $"LLMS config '{configPath}' category '{category.Id}' lacks category title for language '{language}'.");
                    }
                }
            }
        }

        Require(config.DefaultPackage, nameof(config.DefaultPackage), configPath);
        Require(config.DefaultNamespace, nameof(config.DefaultNamespace), configPath);
        Require(config.DefaultAxamlNamespace, nameof(config.DefaultAxamlNamespace), configPath);

        foreach (var relatedDoc in config.RelatedDocs)
        {
            if (relatedDoc.Length != 2)
            {
                throw new InvalidOperationException(
                    $"LLMS config '{configPath}' relatedDocs entries must be [title, url] pairs.");
            }

            if (!Uri.TryCreate(relatedDoc[1], UriKind.Absolute, out var url) ||
                !(string.Equals(url.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal) ||
                  string.Equals(url.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)))
            {
                throw new InvalidOperationException(
                    $"LLMS config '{configPath}' relatedDocs url for '{relatedDoc[0]}' must be an absolute http(s) URL.");
            }
        }
    }

    private static void Require(string value, string fieldName, string configPath)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"LLMS config '{configPath}' must define '{fieldName}'.");
        }
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex ProjectIdRegex();
}
