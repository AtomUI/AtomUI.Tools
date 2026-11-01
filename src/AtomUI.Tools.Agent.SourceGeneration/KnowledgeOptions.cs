using Microsoft.CodeAnalysis.Diagnostics;

namespace AtomUI.Tools.Agent.SourceGeneration;

/// <summary>Generator switches read from MSBuild properties exposed through <c>CompilerVisibleProperty</c>.</summary>
public sealed class KnowledgeOptions : IEquatable<KnowledgeOptions>
{
    public const string DefaultGeneratorId = "default";

    internal const string EnabledKey = "build_property.AtomUIAgentKnowledge";
    internal const string GeneratorKey = "build_property.AtomUIAgentKnowledgeGenerator";
    internal const string DependencyPrefixesKey = "build_property.AtomUIAgentKnowledgeDependencyPrefixes";
    internal const string PackageIdKey = "build_property.PackageId";
    internal const string VersionKey = "build_property.Version";

    private static readonly IReadOnlyList<string> DefaultDependencyPrefixes = new[] { "AtomUI." };

    private KnowledgeOptions(bool enabled, string generatorId, string? packageId, string? version, IReadOnlyList<string> dependencyPrefixes)
    {
        Enabled = enabled;
        GeneratorId = generatorId;
        PackageId = packageId;
        Version = version;
        DependencyPrefixes = dependencyPrefixes;
    }

    /// <summary><c>true</c> only when <c>AtomUIAgentKnowledge</c> is <c>true</c> (case-insensitive).</summary>
    public bool Enabled { get; }

    /// <summary>The selected generator id; <c>default</c> when the property is empty.</summary>
    public string GeneratorId { get; }

    public string? PackageId { get; }

    public string? Version { get; }

    public IReadOnlyList<string> DependencyPrefixes { get; }

    public static KnowledgeOptions From(AnalyzerConfigOptions globalOptions)
    {
        if (globalOptions is null)
        {
            throw new ArgumentNullException(nameof(globalOptions));
        }

        var enabled = string.Equals(Read(globalOptions, EnabledKey), "true", StringComparison.OrdinalIgnoreCase);
        var generatorId = Read(globalOptions, GeneratorKey) ?? DefaultGeneratorId;
        var prefixes = ParsePrefixes(Read(globalOptions, DependencyPrefixesKey));
        return new KnowledgeOptions(enabled, generatorId, Read(globalOptions, PackageIdKey), Read(globalOptions, VersionKey), prefixes);
    }

    public bool Equals(KnowledgeOptions? other)
    {
        if (other is null)
        {
            return false;
        }

        return Enabled == other.Enabled
               && string.Equals(GeneratorId, other.GeneratorId, StringComparison.Ordinal)
               && string.Equals(PackageId, other.PackageId, StringComparison.Ordinal)
               && string.Equals(Version, other.Version, StringComparison.Ordinal)
               && DependencyPrefixes.SequenceEqual(other.DependencyPrefixes, StringComparer.Ordinal);
    }

    public override bool Equals(object? obj) => Equals(obj as KnowledgeOptions);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = Enabled ? 1 : 0;
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(GeneratorId);
            hash = (hash * 397) ^ (PackageId is null ? 0 : StringComparer.Ordinal.GetHashCode(PackageId));
            hash = (hash * 397) ^ (Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version));
            foreach (var prefix in DependencyPrefixes)
            {
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(prefix);
            }

            return hash;
        }
    }

    private static string? Read(AnalyzerConfigOptions options, string key)
    {
        if (!options.TryGetValue(key, out var value))
        {
            return null;
        }

        value = value.Trim();
        return value.Length == 0 ? null : value;
    }

    private static IReadOnlyList<string> ParsePrefixes(string? value)
    {
        if (value is null)
        {
            return DefaultDependencyPrefixes;
        }

        var prefixes = value.Split(';')
                            .Select(p => p.Trim())
                            .Where(p => p.Length > 0)
                            .ToArray();
        return prefixes.Length == 0 ? DefaultDependencyPrefixes : prefixes;
    }
}
