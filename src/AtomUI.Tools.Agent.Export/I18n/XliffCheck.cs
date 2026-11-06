using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Export.I18n;

/// <summary>
/// Translation units to fix, each list sorted by ordinal ID. <see cref="Stale"/>: the unit was translated from a source
/// that differs from the current English summary. <see cref="Missing"/>: the entry has a summary but no unit.
/// </summary>
public sealed record CheckResult(IReadOnlyList<string> Stale, IReadOnlyList<string> Missing);

/// <summary>
/// Compares a member translation file with the knowledge manifest it translates.
/// </summary>
public static class XliffCheck
{
    /// <summary>
    /// Expects a unit for every component, data type and enum of the manifest and for their own members that have a
    /// <c>summary</c>: properties, events and methods whose <c>declaredBy</c> is a type of this assembly, and enum
    /// members. A declarer from another assembly carries an <c>@&lt;version&gt;</c> suffix (for example
    /// <c>T:Avalonia.Controls.ContentControl@12.1.4</c>); those inherited members are neither expected nor compared. An enum referenced from another assembly carries the
    /// same <c>@&lt;version&gt;</c> suffix in its ID (for example <c>T:Avalonia.Controls.PlacementMode@12.1.4</c>); it
    /// and its members are external as well and are neither expected nor compared.
    /// </summary>
    public static CheckResult Run(XliffDocument document, KnowledgeDocument manifest)
    {
        var stale = new List<string>();
        var missing = new List<string>();
        foreach (var (id, summary) in CollectSummaries(manifest))
        {
            if (!document.Units.TryGetValue(id, out var unit))
            {
                missing.Add(id);
            }
            else if (!string.Equals(unit.Source, summary, StringComparison.Ordinal))
            {
                stale.Add(id);
            }
        }

        return new CheckResult(stale, missing);
    }

    private static SortedDictionary<string, string> CollectSummaries(KnowledgeDocument manifest)
    {
        // A base component in the same assembly lists the same own members as its derived components: keyed by ID.
        var summaries = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var component in manifest.Components)
        {
            Add(summaries, component.Id, component.Summary);
            foreach (var property in component.Properties)
            {
                AddOwn(summaries, property.Id, property.DeclaredBy, property.Summary);
            }

            foreach (var routedOrClrEvent in component.Events)
            {
                AddOwn(summaries, routedOrClrEvent.Id, routedOrClrEvent.DeclaredBy, routedOrClrEvent.Summary);
            }

            foreach (var method in component.Methods)
            {
                AddOwn(summaries, method.Id, method.DeclaredBy, method.Summary);
            }
        }

        foreach (var dataType in manifest.DataTypes)
        {
            Add(summaries, dataType.Id, dataType.Summary);
            foreach (var property in dataType.Properties)
            {
                AddOwn(summaries, property.Id, property.DeclaredBy, property.Summary);
            }
        }

        foreach (var enumType in manifest.Enums)
        {
            if (enumType.Id.Contains('@', StringComparison.Ordinal))
            {
                continue;
            }

            Add(summaries, enumType.Id, enumType.Summary);
            foreach (var member in enumType.Members)
            {
                Add(summaries, member.Id, member.Summary);
            }
        }

        return summaries;
    }

    private static void AddOwn(SortedDictionary<string, string> summaries, string id, string declaredBy, string? summary)
    {
        if (declaredBy.Contains('@', StringComparison.Ordinal))
        {
            return;
        }

        Add(summaries, id, summary);
    }

    private static void Add(SortedDictionary<string, string> summaries, string id, string? summary)
    {
        if (string.IsNullOrWhiteSpace(summary))
        {
            return;
        }

        summaries.TryAdd(id, summary);
    }
}
