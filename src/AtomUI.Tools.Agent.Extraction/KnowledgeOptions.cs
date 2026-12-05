using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Extraction;

/// <summary>Package facts resolved by the caller for one product compilation.</summary>
public sealed class KnowledgeOptions
{
    public string? PackageId { get; init; }
    public string? Version { get; init; }
    public int Standard { get; init; } = 1;
    public IReadOnlyList<DependencyKnowledge> Dependencies { get; init; } = [];
}
