namespace AtomUI.Tools.LLMsGenerator.Catalog;

public enum LLMsAggregateKind
{
    Full,
    Small,
    Semantic
}

/// <summary>
/// The only place where LLMS library path shapes are composed. Every path is relative to the library root,
/// '/'-separated and without a leading "./".
/// </summary>
public static class LLMsPaths
{
    public const string RootIndex = "llms.txt";

    public const string RootManifest = "manifest.json";

    public const string ControlsDirectory = "controls";

    public static string KindName(LLMsAggregateKind kind)
    {
        return kind switch
        {
            LLMsAggregateKind.Full => "full",
            LLMsAggregateKind.Small => "small",
            LLMsAggregateKind.Semantic => "semantic",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };
    }

    public static string VersionRoot(string product, string version)
    {
        return $"{product}/{version}";
    }

    public static string ControlIndex(string product, string version, string control, string lang)
    {
        return $"{VersionRoot(product, version)}/{ControlsDirectory}/{control}/index-{lang}.md";
    }

    public static string ControlSemantic(string product, string version, string control, string lang)
    {
        return $"{VersionRoot(product, version)}/{ControlsDirectory}/{control}/semantic-{lang}.md";
    }

    public static string VersionIndex(string product, string version, string lang, string defaultLang)
    {
        return $"{VersionRoot(product, version)}/{IndexFileName(lang, defaultLang)}";
    }

    public static string Aggregate(string product, string version, LLMsAggregateKind kind, string lang)
    {
        var extension = kind == LLMsAggregateKind.Semantic ? "md" : "txt";
        return $"{VersionRoot(product, version)}/llms-{KindName(kind)}-{lang}.{extension}";
    }

    public static string VersionManifest(string product, string version)
    {
        return $"{VersionRoot(product, version)}/{RootManifest}";
    }

    public static string ProductEntry(string product, string lang, string defaultLang)
    {
        return $"{product}/{IndexFileName(lang, defaultLang)}";
    }

    public static string ProductManifest(string product)
    {
        return $"{product}/{RootManifest}";
    }

    /// <summary>
    /// Relative link from <paramref name="fromDirectory"/> to <paramref name="path"/>, both library-relative
    /// (an empty <paramref name="fromDirectory"/> is the library root). Links into the directory start with "./";
    /// links that leave it start with "../".
    /// </summary>
    public static string Relative(string fromDirectory, string path)
    {
        var fromSegments = Split(fromDirectory);
        var pathSegments = Split(path);
        var common = 0;
        while (common < fromSegments.Length &&
               common < pathSegments.Length &&
               string.Equals(fromSegments[common], pathSegments[common], StringComparison.Ordinal))
        {
            common++;
        }

        var segments = Enumerable.Repeat("..", fromSegments.Length - common)
                                 .Concat(pathSegments.Skip(common))
                                 .ToArray();
        var relative = string.Join("/", segments);
        return common == fromSegments.Length ? $"./{relative}" : relative;
    }

    private static string IndexFileName(string lang, string defaultLang)
    {
        return string.Equals(lang, defaultLang, StringComparison.Ordinal) ? RootIndex : $"llms-{lang}.txt";
    }

    private static string[] Split(string path)
    {
        return path.Split('/', StringSplitOptions.RemoveEmptyEntries);
    }
}
