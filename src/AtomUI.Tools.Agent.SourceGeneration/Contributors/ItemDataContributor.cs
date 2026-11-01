using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Contributors;

/// <summary>
/// Item data contracts (K21): every <c>ItemData</c> type of a component's <c>LLMsExport</c> is linked to the declared items
/// property (resolved on the base chain) and to the exported data types that are, derive from or implement it (interfaces
/// excluded). Entries are ordered by items property, then data type id, so declaration order does not matter.
/// </summary>
internal sealed class ItemDataContributor : IKnowledgeContributor
{
    public string Id => "builtin.itemdata";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var compilation = context.Compilation;
        var exports = context.Exports;
        foreach (var component in knowledge.Document.Components)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (TypeChain.FindSourceType(component.Id, compilation) is not { } type
                || exports.FindComponent(type) is not { } export)
            {
                continue;
            }

            foreach (var dataType in export.ItemData.OfType<INamedTypeSymbol>())
            {
                if (!SymbolIds.TryOf(dataType, compilation, out var dataTypeId)
                    || component.ItemData.Any(i => string.Equals(i.DataType, dataTypeId, StringComparison.Ordinal)))
                {
                    continue;
                }

                component.ItemData.Add(new ItemDataKnowledge
                {
                    ItemsProperty = ItemsProperty(type, component.Id, export.ItemsProperty),
                    DataType = dataTypeId,
                    Implementations = Implementations(dataType, exports.DataTypes, compilation),
                });
            }

            component.ItemData.Sort((x, y) =>
            {
                var byProperty = string.CompareOrdinal(x.ItemsProperty, y.ItemsProperty);
                return byProperty != 0 ? byProperty : string.CompareOrdinal(x.DataType, y.DataType);
            });
        }
    }

    /// <summary>The nearest instance property of that name on the base chain; an unresolved name keeps the component's id.</summary>
    private static string ItemsProperty(INamedTypeSymbol component, string componentId, string name)
    {
        foreach (var type in TypeChain.Of(component))
        {
            var property = type.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault(p => !p.IsStatic && !p.IsIndexer);
            if (property is not null && SymbolIds.TryDocId(property, out var id))
            {
                return id;
            }
        }

        return "P:" + componentId.Substring(2) + "." + name;
    }

    private static List<string> Implementations(INamedTypeSymbol dataType, IReadOnlyList<INamedTypeSymbol> candidates, Compilation compilation)
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var candidate in candidates)
        {
            if (candidate.TypeKind == TypeKind.Interface || !Is(candidate, dataType) || !SymbolIds.TryOf(candidate, compilation, out var id))
            {
                continue;
            }

            ids.Add(id);
        }

        return ids.ToList();
    }

    private static bool Is(INamedTypeSymbol candidate, INamedTypeSymbol dataType)
    {
        if (WellKnownTypes.FindBase(candidate, dataType.OriginalDefinition) is not null)
        {
            return true;
        }

        return candidate.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, dataType.OriginalDefinition));
    }
}
