using AtomUI.Tools.Agent.Knowledge;
using AtomUI.Tools.Agent.SourceGeneration.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.SourceGeneration.Contributors;

/// <summary>
/// Data types (K21): the exported data types of <see cref="KnowledgeContext.Exports"/> (<c>LLMsExportDataTypes</c> plus the
/// automatic item data types and their implementations, minus <c>LLMsExclude</c>; classes, records, interfaces; plain structs
/// have no schema kind and are skipped). <c>properties</c> are the type's own public instance properties (<c>kind=clr</c>)
/// not excluded by name, <c>implements</c> the exported data type interfaces it implements. Ordered by id.
/// </summary>
internal sealed class DataTypeContributor : IKnowledgeContributor
{
    public string Id => "builtin.datatypes";

    public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge)
    {
        var compilation = context.Compilation;
        var types = new WellKnownTypes(compilation);
        var exports = context.Exports;
        var result = new List<DataTypeKnowledge>();
        foreach (var type in exports.DataTypes)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (KindOf(type) is not { } kind || !SymbolIds.TryOf(type, compilation, out var id))
            {
                continue;
            }

            var excluded = exports.ExcludedMemberNames(type);
            var properties = new List<PropertyKnowledge>();
            foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
            {
                if (!excluded.Contains(property.Name)
                    && PropertyContributor.DescribeClr(property, id, context, types) is { } described)
                {
                    properties.Add(described);
                }
            }

            properties.Sort((x, y) => string.CompareOrdinal(x.Name, y.Name));
            var implements = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var contract in type.AllInterfaces)
            {
                if (exports.IsDataType(contract) && SymbolIds.TryOf(contract, compilation, out var contractId))
                {
                    implements.Add(contractId);
                }
            }

            result.Add(new DataTypeKnowledge
            {
                Id = id,
                Name = type.Name,
                Kind = kind,
                Namespace = type.ContainingNamespace.IsGlobalNamespace ? "" : type.ContainingNamespace.ToDisplayString(),
                Summary = DocComments.Summary(type, context.ReferenceDocs),
                Properties = properties,
                Implements = implements.ToList(),
            });
        }

        result.Sort((x, y) => string.CompareOrdinal(x.Id, y.Id));
        knowledge.Document.DataTypes.AddRange(result);
    }

    private static string? KindOf(INamedTypeSymbol type)
        => type.TypeKind switch
        {
            TypeKind.Interface => "interface",
            TypeKind.Class => type.IsRecord ? "record" : "class",
            TypeKind.Struct when type.IsRecord => "record",
            _ => null,
        };
}
